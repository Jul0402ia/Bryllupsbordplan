using Bryllupsbordplan.Application;
using Bryllupsbordplan.Domain;
using Microsoft.AspNetCore.Components;

namespace Bryllupsbordplan.Components.Pages;

public partial class Home
{
    [Inject] private IPlanCatalog Catalog { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;
    [SupplyParameterFromQuery(Name = "plan")] public string? RequestedPlan { get; set; }

    private PlanCatalog? _catalog;
    private Guid _openPlanId;
    private string _draftPlanName = "";
    private SavedPlan? OpenPlan => _catalog?.Plans.FirstOrDefault(plan => plan.Id == _openPlanId);
    private bool CatalogDisabled => !_interactive || _loading || _busy;

    private async Task OpenPlanAsync()
    {
        _catalog = await Catalog.ReadAsync();
        bool found = Guid.TryParse(RequestedPlan, out Guid requested) && _catalog.Plans.Any(plan => plan.Id == requested);
        _openPlanId = found ? requested : _catalog.ActivePlanId;
        if (RequestedPlan is not null && !found)
            ShowNotice("Den valgte bordplan findes ikke længere. En anden bordplan er åbnet.");
        _plan = await Plans.OpenAsync(_openPlanId);
    }

    private Task SwitchPlanAsync(string? value) =>
        Guid.TryParse(value, out Guid id) && id != _openPlanId
            ? RunCatalogActionAsync(async () =>
            {
                await Catalog.SelectAsync(id);
                NavigateToPlan(id);
            }, ShowNotice)
            : Task.CompletedTask;

    private void OpenPlanDialog(DialogKind dialog)
    {
        _draftPlanName = dialog == DialogKind.RenamePlan ? OpenPlan?.Name ?? "" : "";
        _dialogError = null;
        _dialog = dialog;
    }

    private Task SavePlanAsync() => RunCatalogActionAsync(async () =>
    {
        if (_dialog == DialogKind.RenamePlan)
        {
            _catalog = await Catalog.RenameAsync(_openPlanId, _draftPlanName);
            CloseDialog();
        }
        else
        {
            Guid? source = _dialog == DialogKind.CopyPlan ? _openPlanId : null;
            Guid id = await Catalog.CreateAsync(_draftPlanName, source);
            NavigateToPlan(id);
        }
    }, error => _dialogError = error);

    private Task DeletePlanAsync() => RunCatalogActionAsync(async () =>
    {
        Guid next = await Catalog.DeleteAsync(_openPlanId);
        NavigateToPlan(next);
    }, error => _dialogError = error);

    private void NavigateToPlan(Guid id) => Navigation.NavigateTo($"/?plan={id:D}", forceLoad: true);

    private async Task RunCatalogActionAsync(Func<Task> action, Action<string> showError)
    {
        if (CatalogDisabled)
            return;

        _notice = null;
        _dialogError = null;
        _busy = true;
        try
        {
            await action();
            _saveFailed = false;
        }
        catch (PlanRuleException exception)
        {
            showError(exception.Message);
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "Could not update the seating plan catalog.");
            showError("Bordplanerne kunne ikke opdateres. Prøv igen om et øjeblik.");
            _saveFailed = true;
        }
        finally
        {
            _busy = false;
        }
    }
}
