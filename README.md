# Bryllupsbordplan

Dansk bordplanlægger med et lokale set oppefra, tre bordformer og nummererede stole. Første leverance dækker de 24 Must-have-historier i kravspecifikationen. Den sidste del af Definition of Done er din egen afprøvning.

## Start på din computer

1. Installér [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), og åbn en terminal i mappen med `Bryllupsbordplan.csproj`.
2. Kør kommandoen herunder.
3. Åbn `http://localhost:5000` i din desktopbrowser. Lad terminalen køre, mens du arbejder.

```sh
dotnet run --urls http://localhost:5000
```

SQLite-filen `AppData/bordplan.db` oprettes automatisk første gang. Når du åbner appen igen, læser den den samme fil. Ved første byg hentes projektets pakker via NuGet.

## Afprøv funktionerne

1. **Opret borde.** Start med det tomme lokale. Brug **Tilføj bord** til at oprette et rundt bord med otte stole, et firkantet bord og et rektangulært bord. Vælg en farve under **Bordfarve**, og åbn bordet igen for at skifte farve. Prøv også at annullere, genbruge et navn og indtaste 0, 21 eller 1,5 som antal stole.
2. **Tilføj gæster.** Skriv for eksempel Anna Jensen, vælg **Vælg emoji**, og prøv et portræt med briller. Klik **Brug emoji** og derefter på plusknappen ved navnefeltet. Prøv også at tilføje ` anna  JENSEN `. Listen skal stadig indeholde én Anna Jensen.
3. **Prøv træk og slip.** Træk Anna fra **Ikke placeret** til en bestemt stol, og se hendes navn ved emojien. Prøv at slippe Peter på Annas stol, på gulvet og på selve bordet. Flyt derefter Anna til en ledig stol ved samme bord og videre til et andet bord. Træk hende tilbage til **Ikke placeret** for at frigive stolen.
4. **Flyt et bord.** Placér Peter ved et bord, og træk bordet hen til kanten af lokalet. Stolene og Peter følger med. Tjek, at et andet bord bliver stående, og at Peters stol har samme nummer.
5. **Redigér.** Klik på et bord eller blyanten i bordoversigten. Ændr navnet og sænk antallet af stole. Vælg præcis de ledige stole, der skal fjernes. Optagede stole er låst. Beholdte stole beholder deres numre og gæster, og stolene fordeles rundt om bordet igen. Hvis bordet får brug for mere plads ved væggen, justeres positionen, så det kan være i lokalet. Prøv også at skifte navn på en placeret gæst.
6. **Prøv sletning.** Åbn sletning af et bord med en gæst. Annullér først, og bekræft derefter. Gæsten dukker op under **Ikke placeret**. Slet til sidst en placeret gæst, og tjek, at stolen bliver ledig.
7. **Kontrollér lagring.** Sammenlign tallene i overblikket med stolene i lokalet. Luk appen med `Ctrl+C`, start den med samme kommando, og tjek positioner, navne, stole og gæsteplaceringer.
8. **Byg en bordrække.** Placér en gæst på en stol ved den højre ende af et rektangulært bord. Klik **Sæt i forlængelse**, vælg bordet til venstre og et firkantet bord til højre, og bekræft. Se efter, at gæsten står under **Ikke placeret**, og at stolene ved samlingen er skjult. Tilføj et tredje bord, og træk rækken ved at tage fat i et af bordene. Brug **Del mellem …** under **Borde** til at åbne én samling og få stolene tilbage.

Du kan også vælge en gæst med et klik og derefter klikke på en stol. Når et bord har tastaturfokus, flytter piletasterne bordet.

## Arkitektur

| Område | Ansvar |
| --- | --- |
| `Components` og `wwwroot/planner.js` | Dansk brugerflade og feedback, mens musen flyttes. Når du slipper, sendes placeringen til C#. |
| `Application/PlanService.cs` | Modtager brugerhandlinger og leverer et samlet øjebliksbillede til brugerfladen. |
| `Domain/SeatingPlan.cs` og `RoomGeometry.cs` | Håndhæver reglerne for navne, stole, gæster og rummets grænser. |
| `Infrastructure` | Indlæser og gemmer via EF Core. Hver ændring sker som én SQLite-transaktion. |

SOLID bruges gennem tydelige ansvarsområder og en afhængighed af grænsefladen `IPlanStore`. I GRASP fungerer `PlanService` som **Controller**, og bordplanen er **Information Expert** for regler, der kræver kendskab til alle gæster og stole.

Gæsten ejer sit portrætvalg og sit brillevalg. SQLite gemmer valgene som en del af gæsten. Blazor genbruger portrætkomponenten i emojivælgeren, gæstelisten og lokalet, mens JavaScript placerer navneskiltene omkring stolene. En database fra den oprindelige version opgraderes automatisk, så dens gæster starter med et neutralt portræt.

Bordfarven gemmes på bordet. Hver samling er en gemt forbindelse fra højre ende på ét bord til venstre ende på det næste. Bordplanen udleder både rækkens placering og de aktive stole fra forbindelserne. Når en samling bekræftes, gemmes forbindelsen, de nye positioner og de berørte gæsters ændrede placering i én SQLite-transaktion.

Pointer-events driver træk og slip. Et regulært udtryk samler gentagne mellemrum i navne. Blazor vedligeholder forbindelsen til serveren med SignalR. SQLite håndterer samtidige databaseændringer, og et unikt indeks beskytter hver stol mod dobbeltplacering.

## Senere funktioner

**Should have** omfatter zoom, skift af form på eksisterende borde, gæstesøgning, færdigstatus og nulstilling. **Could have** omfatter rotation, sletning ved at trække en gæst til en skraldespand og bytning af to gæsters pladser.

Første version arbejder med ét lokale og én bordplan til brug på computer. Borde kan overlappe, sådan som kravspecifikationen tillader.
