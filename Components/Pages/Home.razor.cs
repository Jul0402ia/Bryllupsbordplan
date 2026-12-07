using System.Globalization;
using Bryllupsbordplan.Application;
using Bryllupsbordplan.Components.Planner;
using Bryllupsbordplan.Domain;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Bryllupsbordplan.Components.Pages;

public partial class Home : IAsyncDisposable
{
    private enum DialogKind { None, AddTable, EditTable, DeleteTable, JoinTables, AddDecoration, EditDecorationSize, EditRoomSize, AddGuest, EditGuest, DeleteGuest, AddNeed, EditNeed, DeleteNeed, JoinConflictResult, AddPlan, RenamePlan, CopyPlan, DeletePlan }

    [Inject] private PlanService Plans { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;
    [Inject] private ILogger<Home> Logger { get; set; } = default!;

    private PlanSnapshot _plan = PlanSnapshot.Empty;
    private readonly HashSet<Guid> _removedSeats = [];
    private ElementReference _workspace;
    private DotNetObjectReference<Home>? _reference;
    private IJSObjectReference? _module;
    private IJSObjectReference? _drag;
    private bool _interactive;
    private bool _loading = true;
    private bool _loadFailed;
    private bool _saveFailed;
    private bool _busy;
    private Guid? _selectedGuestId;
    private Dictionary<Guid, string> _draftGuestConflicts = [];
    private string _guestNeedFilter = "";
    private GuestNeedView? _dialogNeed;
    private string _draftNeedLabel = "";
    private GuestNeedColor _draftNeedColor;
    private List<GuestNeedInput> _draftGuestNeeds = [];
    private string? _notice;
    private string? _dialogError;
    private DialogKind _dialog;
    private TableView? _dialogTable;
    private GuestView? _dialogGuest;
    private string _draftName = "";
    private GuestAppearance _draftAppearance;
    private string _draftCapacity = "8";
    private TableShape _draftShape = TableShape.Round;
    private string? _draftColor;
    private string _draftLength = "";
    private string _draftWidth = "";
    private string _draftSeatSpacing = "";
    private bool _useMeasurements;

    private string DraftColor => _draftColor ?? TableVisuals.DefaultColor(_draftShape);
    private string DraftColorChoice
    {
        get => TableVisuals.Colors.Any(color => color.Hex == DraftColor) ? DraftColor : "";
        set => _draftColor = value;
    }

    private bool Disabled => !_interactive || _loading || _loadFailed || _busy;
    private GuestView? SelectedGuest => _plan.Guests.FirstOrDefault(guest => guest.Id == _selectedGuestId);

    private static int MinimumSeatSpacing => RoomGeometry.MinimumSeatSpacingCm;
    private string SeatSpacingHint => TryReadSeatSpacing(out int spacing) && spacing != MinimumSeatSpacing
        ? $"{spacing} cm pr. person" : $"Ca. {MinimumSeatSpacing} cm pr. person";

    private string LengthLabel => _draftShape switch
    {
        TableShape.Round => "Diameter (cm)",
        TableShape.Square => "Sidelængde (cm)",
        _ => "Længde (cm)"
    };

    private int SeatsToRemove => _dialogTable is { } table && CalculatedCapacity is int capacity
        ? Math.Max(0, table.Capacity - capacity)
        : 0;

    private int? MaximumMeasuredCapacity
    {
        get
        {
            if (!_useMeasurements || !TryReadSize(out var size) || !TryReadSeatSpacing(out int spacing))
                return null;

            try { return RoomGeometry.SeatCapacity(_draftShape, size, spacing); }
            catch (PlanRuleException) { return null; }
        }
    }

    private int? CalculatedCapacity
    {
        get
        {
            if (_useMeasurements && _draftShape != TableShape.Oval)
                return MaximumMeasuredCapacity;

            int? maximum = _useMeasurements ? MaximumMeasuredCapacity : SeatingPlan.MaxSeatsPerTable;
            return TryReadCapacity(out int count) && count >= 1 && count <= maximum ? count : null;
        }
    }

    private string DialogTitle => _dialog switch
    {
        DialogKind.AddTable => "Tilføj et bord",
        DialogKind.EditTable => "Rediger bord",
        DialogKind.DeleteTable => "Slet bordet?",
        DialogKind.JoinTables => _pendingJoin?.ReplacingNeighborId is null ? "Sæt borde sammen" : "Flyt samling",
        DialogKind.AddDecoration => "Tilføj dekoration",
        DialogKind.EditDecorationSize => "Angiv størrelse på buffetbordet",
        DialogKind.EditRoomSize => "Rummets mål",
        DialogKind.AddGuest => "Tilføj gæst",
        DialogKind.EditGuest => "Rediger gæst",
        DialogKind.AddNeed => "Tilføj et særligt behov",
        DialogKind.EditNeed => "Rediger særligt behov",
        DialogKind.DeleteNeed => "Slet særligt behov?",
        DialogKind.JoinConflictResult => "Gæster flyttet på grund af konflikter",
        DialogKind.DeleteGuest => "Slet gæsten?",
        DialogKind.AddPlan => "Opret bordplan",
        DialogKind.RenamePlan => "Omdøb bordplan",
        DialogKind.CopyPlan => "Kopiér bordplan",
        DialogKind.DeletePlan => "Slet bordplan?",
        _ => ""
    };

    protected override Task OnInitializedAsync() => LoadAsync();

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
            return;

        _reference = DotNetObjectReference.Create(this);
        _module = await JS.InvokeAsync<IJSObjectReference>("import", "./planner.js");
        _drag = await _module.InvokeAsync<IJSObjectReference>("initialize", _workspace, _reference);
        _interactive = true;
        StateHasChanged();
    }

    private async Task LoadAsync()
    {
        _loading = true;
        _loadFailed = false;
        try
        {
            await OpenPlanAsync();
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "Could not load seating plan.");
            _loadFailed = true;
        }
        finally
        {
            _loading = false;
        }
    }

    private async Task ChangeFloorAsync(RoomFloor floor)
    {
        if (floor != _plan.Floor)
            await ApplyAsync(() => Plans.ChangeRoomFloorAsync(floor), ShowNotice);
    }

    private void OpenNewTable()
    {
        _draftName = "";
        _draftShape = TableShape.Round;
        _draftCapacity = "";
        _draftColor = null;
        _draftLength = "";
        _draftWidth = "";
        _draftSeatSpacing = MinimumSeatSpacing.ToString(CultureInfo.InvariantCulture);
        _useMeasurements = true;
        _dialog = DialogKind.AddTable;
    }

    private void OpenEditTable(TableView table)
    {
        _dialogTable = table;
        _draftName = table.Name;
        _draftShape = table.Shape;
        _draftColor = table.Color;
        _draftLength = table.Size?.LengthCm.ToString(CultureInfo.InvariantCulture) ?? "";
        _draftWidth = table.Size?.WidthCm.ToString(CultureInfo.InvariantCulture) ?? "";
        _draftCapacity = table.Capacity.ToString(CultureInfo.InvariantCulture);
        _draftSeatSpacing = table.SeatSpacingCm.ToString(CultureInfo.InvariantCulture);
        _useMeasurements = table.Size is not null;
        _dialog = DialogKind.EditTable;
    }

    private void OpenDeleteTable(TableView table)
    {
        _dialogTable = table;
        _dialog = DialogKind.DeleteTable;
    }

    private void OpenNewGuest()
    {
        _draftName = "";
        _draftAppearance = default;
        _draftGuestNeeds = [];
        _draftGuestConflicts = [];
        _dialog = DialogKind.AddGuest;
    }

    private void OpenEditGuest(GuestView guest)
    {
        _dialogGuest = guest;
        _draftName = guest.Name;
        _draftAppearance = guest.Appearance;
        _draftGuestConflicts = guest.Conflicts.ToDictionary(
            conflict => conflict.GuestId, conflict => conflict.MinimumBetween.ToString(CultureInfo.InvariantCulture));
        _draftGuestNeeds = guest.Needs.Select(need => new GuestNeedInput(need.Label, need.Color, need.Key)).ToList();
        _dialog = DialogKind.EditGuest;
    }

    private void OpenDeleteGuest(GuestView guest)
    {
        _dialogGuest = guest;
        _dialog = DialogKind.DeleteGuest;
    }

    private void CloseDialog()
    {
        _dialog = DialogKind.None;
        _dialogTable = null;
        _dialogGuest = null;
        _dialogNeed = null;
        _sizedDecorationId = null;
        _dialogError = null;
        _removedSeats.Clear();
        _pendingJoin = null;
        _joinPreview = null;
        _joinConflictRemovals = [];
    }

    private void CapacityChanged(ChangeEventArgs args)
    {
        _draftCapacity = args.Value?.ToString() ?? "";
        ResetSeatSelection();
    }

    private void ChangeDraftShape(TableShape shape)
    {
        _draftShape = shape;
        ResetSeatSelection();
    }

    private void UseTableMeasurements()
    {
        _useMeasurements = true;
        ResetSeatSelection();
    }

    private void ResetSeatSelection()
    {
        _removedSeats.Clear();
        _dialogError = null;
    }

    private bool TryReadSize(out TableSize size)
    {
        size = default;
        if (!int.TryParse(_draftLength, NumberStyles.None, CultureInfo.InvariantCulture, out int length))
            return false;

        int width = length;
        if (RoomGeometry.HasTwoDimensions(_draftShape)
            && !int.TryParse(_draftWidth, NumberStyles.None, CultureInfo.InvariantCulture, out width))
            return false;

        size = new TableSize(length, width);
        return true;
    }

    private void ToggleRemovedSeat(Guid seatId, ChangeEventArgs args)
    {
        if (args.Value is true)
            _removedSeats.Add(seatId);
        else
            _removedSeats.Remove(seatId);
        _dialogError = null;
    }

    private bool TryReadCapacity(out int capacity) =>
        int.TryParse(_draftCapacity.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out capacity);

    private bool TryReadSeatSpacing(out int spacing) =>
        int.TryParse(_draftSeatSpacing, NumberStyles.None, CultureInfo.InvariantCulture, out spacing)
        && spacing >= MinimumSeatSpacing;

    private async Task SaveTableAsync()
    {
        TableSize? size = null;
        int spacing = MinimumSeatSpacing;
        int capacity;
        if (_useMeasurements)
        {
            if (!TryReadSize(out var measured))
            {
                _dialogError = "Angiv bordets mål i hele centimeter.";
                return;
            }

            if (!TryReadSeatSpacing(out spacing))
            {
                _dialogError = $"Angiv mindst {MinimumSeatSpacing} cm bordkant pr. gæst i hele centimeter.";
                return;
            }

            TryReadCapacity(out int requested);
            try { capacity = RoomGeometry.MeasuredSeatCount(_draftShape, measured, spacing, requested); }
            catch (PlanRuleException exception) { _dialogError = exception.Message; return; }
            size = measured;
        }
        else if (!TryReadCapacity(out capacity) || capacity is < 1 or > SeatingPlan.MaxSeatsPerTable)
        {
            _dialogError = "Antallet af stole skal være et helt tal mellem 1 og 20.";
            return;
        }

        if (_dialogTable is { } table)
        {
            var removed = _removedSeats.ToArray();
            await ApplyDialogAsync(() => Plans.EditTableAsync(table.Id, _draftName, capacity, removed, _draftColor, size, spacing));
        }
        else if (size is { } dimensions)
        {
            await ApplyDialogAsync(() => Plans.AddTableAsync(_draftName, _draftShape, dimensions, _draftColor, spacing, capacity));
        }
    }

    private static string ChairDescription(SeatView seat) => seat.Guest is { } guest
        ? $"Stol {seat.Number}, optaget af {guest.Name}"
        : $"Stol {seat.Number}, {(seat.IsActive ? "ledig" : "skjult ved samlingen")}";

    private static GuestNeedInput[] FilledNeeds(List<GuestNeedInput> draft) =>
        draft.Where(need => !string.IsNullOrWhiteSpace(need.Label)).ToArray();

    private void OpenNeedEditor(GuestNeedView? need = null)
    {
        _dialogNeed = need;
        _draftNeedLabel = need?.Label ?? "";
        _draftNeedColor = need?.Color ?? GuestNeedColor.Brown;
        _dialog = need is null ? DialogKind.AddNeed : DialogKind.EditNeed;
    }

    private void OpenDeleteNeed(GuestNeedView need)
    {
        _dialogNeed = need;
        _dialog = DialogKind.DeleteNeed;
    }

    private Task SaveNeedAsync() => _dialogNeed is { } need
        ? ApplyDialogAsync(() => Plans.EditGuestNeedAsync(need.Key, _draftNeedLabel, _draftNeedColor))
        : ApplyDialogAsync(() => Plans.AddGuestNeedAsync(_draftNeedLabel, _draftNeedColor));

    private Task DeleteNeedAsync() => _dialogNeed is { } need
        ? ApplyDialogAsync(() => Plans.DeleteGuestNeedAsync(need.Key))
        : Task.CompletedTask;

    private static GuestConflictInput[] ReadConflicts(Dictionary<Guid, string> draft) =>
        draft.Select(entry => new GuestConflictInput(entry.Key,
            int.TryParse(entry.Value, NumberStyles.None, CultureInfo.InvariantCulture, out int minimum)
                ? minimum : throw new PlanRuleException("Angiv 0 eller et positivt heltal for borde imellem."))).ToArray();

    private Task SaveGuestAsync() => ApplyDialogAsync(() =>
    {
        var needs = FilledNeeds(_draftGuestNeeds);
        var conflicts = ReadConflicts(_draftGuestConflicts);
        return _dialogGuest is { } guest
            ? Plans.EditGuestAsync(guest.Id, _draftName, _draftAppearance, needs, conflicts)
            : Plans.AddGuestAsync(_draftName, _draftAppearance, needs, conflicts);
    });

    private Task ConfirmDeleteAsync()
    {
        if (_dialogTable is { } table)
            return ApplyDialogAsync(() => Plans.DeleteTableAsync(table.Id));
        if (_dialogGuest is { } guest)
            return ApplyDialogAsync(() => Plans.DeleteGuestAsync(guest.Id));
        return Task.CompletedTask;
    }

    private async Task ApplyDialogAsync(Func<Task<PlanSnapshot>> change)
    {
        _dialogError = null;
        if (await ApplyAsync(change, error => _dialogError = error))
            CloseDialog();
    }

    private void PickGuest(GuestView guest) =>
        _selectedGuestId = _selectedGuestId == guest.Id ? null : guest.Id;

    private async Task PickSeatAsync(SeatView seat)
    {
        if (SelectedGuest is { } guest && guest.Id != seat.Guest?.Id)
        {
            await MoveGuestAsync(guest.Id, seat.Id);
        }
        else if (seat.Guest is { } occupant)
        {
            PickGuest(occupant);
        }
    }

    private Task UnplaceSelectedAsync() => SelectedGuest is { IsPlaced: true } guest
        ? MoveGuestAsync(guest.Id, null)
        : Task.CompletedTask;

    [JSInvokable]
    public Task MoveTable(Guid tableId, double x, double y) =>
        InvokeAsync(() => ApplyAsync(() => Plans.MoveTableAsync(tableId, x, y), ShowNotice));

    [JSInvokable]
    public Task DropGuest(Guid guestId, string? seatId, bool toUnplaced) => InvokeAsync(async () =>
    {
        if (Disabled)
            return;

        if (Guid.TryParse(seatId, out Guid chair))
            await MoveGuestAsync(guestId, chair);
        else if (toUnplaced)
            await MoveGuestAsync(guestId, null);
        else
            ShowNotice("Slip gæsten på en ledig stol eller i området Ikke placeret.");

        StateHasChanged();
    });

    private async Task MoveGuestAsync(Guid guestId, Guid? seatId)
    {
        if (await ApplyAsync(() => Plans.MoveGuestAsync(guestId, seatId), ShowNotice))
            _selectedGuestId = null;

        StateHasChanged();
    }

    private void ShowNotice(string message) => _notice = message;

    private async Task<bool> ApplyAsync(Func<Task<PlanSnapshot>> change, Action<string> showError)
    {
        if (Disabled)
            return false;

        _notice = null;
        _busy = true;
        StateHasChanged();
        try
        {
            _plan = await change();
            if (_guestNeedFilter.Length > 0 && !_plan.GuestNeeds.Any(need => need.Key == _guestNeedFilter))
                _guestNeedFilter = "";
            _saveFailed = false;
            if (SelectedGuest is null)
                _selectedGuestId = null;
            return true;
        }
        catch (PlanRuleException exception)
        {
            showError(exception.Message);
            return false;
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "Could not save seating plan change.");
            _saveFailed = true;
            showError("Ændringen kunne ikke gemmes. Prøv igen om et øjeblik.");
            return false;
        }
        finally
        {
            _busy = false;
            StateHasChanged();
        }
    }

    private static string ShapeName(TableShape shape) => shape switch
    {
        TableShape.Round => "Rundt",
        TableShape.Square => "Firkantet",
        TableShape.Oval => "Ovalt",
        _ => "Rektangulært"
    };

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_drag is not null)
            {
                await _drag.InvokeVoidAsync("dispose");
                await _drag.DisposeAsync();
            }
            if (_module is not null)
                await _module.DisposeAsync();
        }
        catch (JSDisconnectedException) { }
        finally
        {
            _reference?.Dispose();
        }
    }
}
