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

1. **Opret borde.** Brug **Tilføj bord**, vælg en form, og indtast målene i centimeter. Et rektangulært bord på 320 × 80 cm giver ti stole med beregningen på cirka 80 cm bordkant pr. person. Vælg en af de otte farver under **Bordfarve**, og åbn bordet igen for at skifte farve.
2. **Tilføj gæster.** Skriv for eksempel Anna Jensen, vælg **Vælg emoji**, og prøv et portræt med briller. Klik **Brug emoji** og derefter på plusknappen ved navnefeltet. Prøv også at tilføje ` anna  JENSEN `. Listen skal stadig indeholde én Anna Jensen.
3. **Prøv træk og slip.** Træk Anna fra **Ikke placeret** til en bestemt stol, og se hendes navn ved emojien. Prøv at slippe Peter på Annas stol, på gulvet og på selve bordet. Flyt derefter Anna til en ledig stol ved samme bord og videre til et andet bord. Træk hende tilbage til **Ikke placeret** for at frigive stolen.
4. **Flyt et bord.** Placér Peter ved et bord, og træk bordet hen til kanten af lokalet. Stolene og Peter følger med. Tjek, at et andet bord bliver stående, og at Peters stol har samme nummer.
5. **Redigér.** Klik på et bord eller blyanten i bordoversigten. Ændr navnet, og gør bordet mindre for at reducere antallet af stole. Ældre borde med et manuelt stoleantal kan stadig redigeres via **Antal stole**. Vælg præcis de ledige stole, der skal fjernes. Optagede stole er låst. Prøv også at skifte navn på en placeret gæst.
6. **Prøv sletning.** Åbn sletning af et bord med en gæst. Annullér først, og bekræft derefter. Gæsten dukker op under **Ikke placeret**. Slet til sidst en placeret gæst, og tjek, at stolen bliver ledig.
7. **Kontrollér lagring.** Sammenlign tallene i overblikket med stolene i lokalet. Luk appen med `Ctrl+C`, start den med samme kommando, og tjek positioner, navne, stole og gæsteplaceringer.
8. **Byg et U.** Opret et rektangulært bord på 320 × 80 cm og to på 160 × 80 cm. Tryk **R**, når de to korte borde har fokus, eller brug drejeknappen under **Borde**. Træk deres korte ender op til hver sin ende af den lange bordkant. Slip, når en kant markeres. Bekræft, hvis gæster på dækkede stole skal flyttes til **Ikke placeret**. De frie stole mellem samlingerne kan bruges. Brug **Del mellem …** under **Borde** for at åbne én samling og få dens stole tilbage.
9. **Brug zoom.** Brug **+** og **−** under lokalet. Scroll i lokalet, når du er zoomet ind, og klik på procenten for at vende tilbage til 100 %. Hold **Alt** nede, hvis et bord skal flyttes frit tæt på andre borde.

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

Bordet ejer sin farve, sine mål og sin rotation. Hver samling gemmes som en forbindelse mellem to borde. C# validerer placeringen og beregner, hvilke stole et andet bord dækker. JavaScript viser den foreslåede samling under træk og styrer zoom i browseren. SQLite gemmer forbindelsen, bordpositionerne og eventuelle ændrede gæsteplaceringer i én transaktion.

Pointer-events driver træk og slip. Et regulært udtryk samler gentagne mellemrum i navne. Blazor vedligeholder forbindelsen til serveren med SignalR. SQLite håndterer samtidige databaseændringer, og et unikt indeks beskytter hver stol mod dobbeltplacering.

## Senere funktioner

**Should have** omfatter skift af form på eksisterende borde, gæstesøgning, færdigstatus og nulstilling. **Could have** omfatter sletning ved at trække en gæst til en skraldespand og bytning af to gæsters pladser.

Lokalet svarer til 12,8 × 8,0 meter. Appen understøtter op til 20 stole pr. bord. Borde, der står frit, kan overlappe.
