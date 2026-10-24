# Release Name Wheel - plan tehnic de implementare

> Actualizare 2026-10-24: ținta activă este găzduirea web internă cu login simplu și polling REST, fără extinderea arhitecturii. ADR 0003 înlocuiește cerințele de realtime business, Entra și Azure din acest plan. Pentru finalizare și instalare, vezi `docs/implementation-status.md` și `docs/internal-hosting.md`.

> Pentru implementarea efectivă se urmează `docs/plan-executie-implementare.md`. Progresul, verificările și următorul pas sunt păstrate în `docs/implementation-status.md` și trebuie actualizate după fiecare etapă.

## 1. Scop si concluzie arhitecturala

MVP-ul va fi implementat ca un monolit modular, cu:

- frontend Flutter Web;
- backend ASP.NET Core Web API pe .NET 10;
- Azure SQL Database pentru persistenta si concurenta;
- Azure SignalR Service, in modul Default, pentru notificari in timp real;
- Microsoft Entra ID single-tenant prin Azure App Service Authentication (Easy Auth);
- un singur Azure App Service care expune `/api/v1`, `/hubs` si fisierele Flutter din `wwwroot`;
- Application Insights/OpenTelemetry pentru observabilitate;
- Bicep pentru infrastructura reproductibila.

Principiul central este: **backend-ul este singura sursa de adevar**. Flutter afiseaza starea, valideaza pentru feedback rapid si animeaza rezultatul deja decis de server; nu decide castigatorul si nu detine reguli de autorizare.

```mermaid
flowchart LR
    U[Browser / Flutter Web] --> EA[App Service Easy Auth\nMicrosoft Entra ID]
    EA --> APP[ASP.NET Core .NET 10\nREST + SignalR Hub + Flutter static]
    APP --> SQL[(Azure SQL)]
    APP --> SIG[Azure SignalR Service\nDefault mode]
    APP --> AI[Application Insights]
    APP -. Managed Identity .-> SQL
    APP -. Managed Identity .-> SIG
    SIG --> U
```

## 2. Starea curenta a repository-ului

La momentul analizei exista deja:

- `API/FS.Wheel.API`: proiect ASP.NET Core generat, target `net10.0`, cu controller-ul demonstrativ WeatherForecast;
- `FE/wheel`: proiect Flutter generat, Flutter 3.44.6 / Dart 3.12.2, cu aplicatia counter implicita;
- SDK .NET 10.0.400 si runtime ASP.NET Core 10.0.11 instalate local.

Directoarele `API/` si `FE/` sunt neversionate, iar in ele exista artefacte locale (`.vs`, `obj`, `.dart_tool`, `build`, fisiere IDE). Prima etapa nu trebuie sa recreeze proiectele, ci sa le curete si sa le transforme in fundatia monorepo-ului.

## 3. Clarificari necesare inainte de cod

Urmatoarele decizii trebuie inregistrate intr-un ADR scurt. Recomandarile implicite sunt suficient de sigure pentru MVP:

1. Numai `SystemAdmin` poate crea un Product Space; apoi deleaga unul sau mai multi manageri.
2. Managerul poate propune daca are si membership activ de tip Member/Manager.
3. Start necesita minimum doua propuneri active.
4. Propunerile necastigatoare nu sunt expuse niciodata prin UI sau API-urile de produs.
5. Litera rundei este una dintre `A-Z` pentru MVP. Numele propus poate contine Unicode, dar primul caracter semnificativ trebuie sa corespunda literei ASCII a rundei, case-insensitive.
6. Durata implicita este 5 secunde, configurabila intre 1 si 15 secunde.
7. Dupa `Z`, managerul alege explicit litera urmatoare sau porneste un ciclu nou de la `A`.
8. Retentia propunerilor necastigatoare si accesul operational la audit trebuie aprobate de responsabilul de date/securitate.
9. Pentru MVP se foloseste un singur App Service instance sau o strategie de revocare SignalR compatibila cu scale-out. Aceasta decizie afecteaza deconectarea imediata a unui membru eliminat.

## 4. Structura tinta a monorepo-ului

```text
FsWheel/
  API/
    FS.Wheel.slnx
    Directory.Build.props
    Directory.Packages.props
    src/
      FS.Wheel.Api/               # HTTP, SignalR, auth, composition root
      FS.Wheel.Core/              # domain + application use cases/contracts
      FS.Wheel.Infrastructure/    # EF Core, Azure, outbox, identity adapters
    tests/
      FS.Wheel.UnitTests/
      FS.Wheel.IntegrationTests/
  FE/
    wheel/
      lib/
      test/
      integration_test/
  infra/
    bicep/
      main.bicep
      modules/
      parameters/
  docs/
    adr/
    api/
    runbook/
  scripts/
  .github/workflows/
  .editorconfig
  .gitignore
  README.md
```

Trei proiecte de productie pe backend pastreaza separarea responsabilitatilor fara a fragmenta excesiv MVP-ul:

- `Api` depinde de `Core` si `Infrastructure`;
- `Infrastructure` implementeaza interfetele din `Core`;
- `Core` nu depinde de ASP.NET Core, EF Core sau Azure.

## 5. Plan backend - ASP.NET Core .NET 10

### 5.1 Fundatia tehnica

Configurare initiala:

- target comun `net10.0`, nullable si analyzers active;
- central package management prin `Directory.Packages.props`;
- Controllers pentru API-ul REST; OpenAPI disponibil in Development si generat ca artefact CI;
- `ProblemDetails` comun, cu extensiile `code`, `traceId` si, pentru conflicte, `currentVersion`;
- health checks separate: `/health/live` si `/health/ready`;
- UTC peste tot si `TimeProvider` injectat pentru teste;
- JSON configurat explicit, inclusiv enum-uri ca string si contract stabil camelCase;
- rate limiting pe submit, administrare membership si draw;
- request logging cu redaction; textul propunerilor nu intra in loguri sau telemetry.

Pachete/capabilitati orientative, aliniate pe versiunea majora 10:

- EF Core SQL Server si EF Core Design;
- Azure Identity;
- Microsoft Azure SignalR SDK;
- OpenTelemetry/Application Insights;
- ASP.NET Core OpenAPI;
- un framework de validare doar daca reduce duplicarea; regulile de domeniu raman in `Core`.

### 5.2 Organizare pe capabilitati

In fiecare proiect, codul se organizeaza pe feature, nu pe foldere globale de tip `Services`/`Helpers`:

```text
Features/
  Identity/
  Projects/
  Memberships/
  Rounds/
  Submissions/
  Draw/
  History/
```

Un feature contine request/response DTO, handler/use case, validator, autorizare si mapping. Controller-ele raman subtiri si nu acceseaza direct `DbContext`.

### 5.3 Model de domeniu si persistenta

Entitati principale:

- `User`: `Id`, `TenantId`, `EntraObjectId`, `Email`, `NormalizedEmail`, `DisplayName`, `IsActive`, timestamps;
- `ProductSpace`: `Id`, `Name`, `Slug`, `IsArchived`, `RowVersion`, timestamps;
- `ProjectMembership`: `Id`, `ProjectId`, `UserId?`, `InvitedEmail`, `NormalizedInvitedEmail`, `Role`, `Status`, timestamps;
- `ReleaseRound`: `Id`, `ProjectId`, `Sequence`, `RequiredLetter`, `Prompt`, `Status`, `SpinDurationMs`, `OpenedAtUtc`, `LockedAtUtc`, `StartedAtUtc`, `SpinEndsAtUtc`, `CompletedAtUtc`, `SelectedSubmissionId`, `RowVersion`;
- `Submission`: `Id`, `RoundId`, `UserId`, `ProposedName`, `NormalizedName`, timestamps, `DeletedAtUtc`;
- `DrawAudit`: `RoundId`, `CandidateCount`, `AlgorithmVersion`, `CandidateSetHash`, `SelectionIndex`, `CreatedAtUtc`;
- `AuditEvent`: actor, proiect, runda, actiune, timestamp si metadata fara date sensibile;
- `IdempotencyRecord`: actor, operatie, idempotency key, status si raspunsul stabil;
- `OutboxMessage`: eveniment, payload, momentul publicarii si retry count.

Constrangeri obligatorii in SQL:

- unic `(TenantId, EntraObjectId)`;
- unic membership activ/invitat pe proiect si identitate/adresa normalizata;
- unic `(RoundId, UserId)` pentru submission activ;
- unic `(RoundId, NormalizedName)` pentru submission activ;
- unic `DrawAudit.RoundId`;
- o singura runda activa pe proiect; se implementeaza printr-un slot activ calculat sau alta constrangere SQL verificabila, nu doar prin cod;
- `SpinDurationMs` intre 1000 si 15000;
- `RowVersion` SQL Server pe agregatele modificate concurent;
- `DeleteBehavior.Restrict` pentru istoricul care nu trebuie sters in cascada.

Normalizarea propunerii se implementeaza o singura data in Core:

1. Unicode Normalization Form C;
2. trim la capete;
3. colapsarea secventelor de whitespace la un singur spatiu;
4. validarea 2-40 caractere/grapheme conform deciziei de produs;
5. caractere permise: litere Unicode, cifre, spatiu, cratima, apostrof;
6. comparatie case-insensitive stabila pentru cheia normalizata;
7. validarea literei obligatorii dupa eliminarea whitespace-ului initial.

Frontend-ul poate replica regula pentru feedback, dar API-ul recalculeaza intotdeauna `NormalizedName` si ignora orice valoare normalizata trimisa de client.

### 5.4 State machine pentru runda

Tranzitii permise:

```text
Draft -> Open -> Locked -> Spinning -> Completed
  |        |        |
  +--------+--------+-> Cancelled
```

Reguli de implementare:

- tranzitiile sunt metode explicite de domeniu; statusul nu are setter public;
- o tranzitie ilegala produce `409 Conflict` cu un cod stabil, de exemplu `round.invalid_state`;
- submit/edit/delete verifica membership-ul si statusul rundei in aceeasi unitate tranzactionala;
- `/draw` accepta `Open` sau `Locked`: daca runda este `Open`, o ingheata implicit; apoi o trece atomic in `Spinning`;
- `SelectedSubmissionId` se persista inainte de notificarea clientilor si nu mai poate fi schimbat;
- starea `Locked` ramane utila pentru blocarea manuala, dar nu este necesar ca UI-ul sa faca un apel separat inainte de Start.

### 5.5 Algoritmul de extragere

`DrawService` este un use case separat de controller si urmeaza pasii:

1. valideaza identitatea si rolul de manager pentru proiectul rundei;
2. incepe execution strategy EF Core si tranzactia;
3. incarca runda si versiunea concurenta;
4. cauta un `IdempotencyRecord` pentru aceeasi cheie si, daca exista, returneaza rezultatul initial;
5. daca runda este deja `Spinning` sau `Completed`, returneaza snapshot-ul existent fara o noua selectie;
6. citeste propunerile active intr-o ordine stabila, de exemplu dupa `Id`;
7. verifica pragul minim;
8. alege indexul cu `RandomNumberGenerator.GetInt32(candidateCount)` printr-o interfata injectabila;
9. persista `SelectedSubmissionId`, `StartedAtUtc`, `SpinEndsAtUtc`, statusul `Spinning`, `DrawAudit`, idempotency record si mesajul outbox;
10. face commit;
11. publica `SpinStarted` numai dupa commit.

Finalizarea dupa durata animatiei nu trebuie sa depinda exclusiv de un `Task.Delay` din request. Se folosesc doua mecanisme complementare:

- un `BackgroundService` cauta periodic rundele `Spinning` cu `SpinEndsAtUtc <= now`, le finalizeaza idempotent si publica `DrawCompleted` prin outbox;
- orice `GET state` reconciliaza defensiv o runda expirata, astfel incat refresh-ul sa repare starea chiar dupa restart/redeploy.

In App Service se activeaza `Always On`. Outbox-ul elimina fereastra in care tranzactia este salvata, dar procesul moare inainte de publicarea SignalR.

### 5.6 Autentificare si autorizare

Productie:

- App Service Authentication cu Microsoft Entra ID, workforce/single tenant, `Require authentication`;
- accesarea initiala a aplicatiei declanseaza redirectul Easy Auth inainte ca Flutter sa fie incarcat; Flutter nu implementeaza propriul flux OAuth si nu stocheaza tokenuri in local storage;
- API-ul construieste identitatea locala din claims validate: `TenantId + EntraObjectId` reprezinta cheia stabila;
- e-mailul este folosit doar pentru asocierea invitatiei initiale si poate fi actualizat;
- Easy Auth autentifica utilizatorul, dar autorizarea per Product Space ramane in aplicatie.

Dezvoltare locala:

- un auth handler de development produce identitati de test configurate, activ numai in `Development`;
- aplicatia refuza sa porneasca in alt mediu daca dev auth este activ;
- headerele Easy Auth furnizate arbitrar de client nu sunt de incredere in afara infrastructurii App Service.

Autorizare:

- politici ASP.NET Core pentru `SystemAdmin`, `ProjectMember`, `ProjectManager`;
- resource-based authorization pe fiecare `ProjectId`/`RoundId`;
- verificare anti-IDOR in teste: un manager al proiectului A nu citeste/modifica proiectul B;
- DTO-urile sunt mapate manual/proiectate direct si nu serializeaza entitati EF, pentru a evita expunerea accidentala a propunerilor.

### 5.7 Contract API v1

Rutele recomandate:

| Metoda | Ruta | Scop |
|---|---|---|
| GET | `/api/v1/me` | Profil, capabilitati globale si proiecte accesibile |
| GET | `/api/v1/projects` | Lista proiectelor utilizatorului |
| POST | `/api/v1/projects` | Creare Product Space |
| GET | `/api/v1/projects/{projectId}` | Detalii proiect si runda activa |
| PATCH | `/api/v1/projects/{projectId}` | Redenumire/arhivare cu `If-Match` |
| GET | `/api/v1/projects/{projectId}/members` | Lista membership/invitatii; manager |
| POST | `/api/v1/projects/{projectId}/members` | Invitatie/membership nou |
| PATCH | `/api/v1/projects/{projectId}/members/{membershipId}` | Rol/status |
| DELETE | `/api/v1/projects/{projectId}/members/{membershipId}` | Dezactivare/eliminare logica |
| POST | `/api/v1/projects/{projectId}/rounds` | Creare Draft |
| PATCH | `/api/v1/rounds/{roundId}` | Configurare Draft cu `If-Match` |
| POST | `/api/v1/rounds/{roundId}/open` | Draft -> Open |
| POST | `/api/v1/rounds/{roundId}/lock` | Open -> Locked |
| POST | `/api/v1/rounds/{roundId}/cancel` | Anulare valida |
| PUT | `/api/v1/rounds/{roundId}/submission` | Upsert propunere proprie |
| DELETE | `/api/v1/rounds/{roundId}/submission` | Soft delete propunere proprie |
| POST | `/api/v1/rounds/{roundId}/draw` | Extragere idempotenta |
| GET | `/api/v1/rounds/{roundId}/state` | Snapshot pentru refresh/reconectare |
| GET | `/api/v1/rounds/{roundId}/participation` | Lista nominala fara propuneri; manager |
| GET | `/api/v1/projects/{projectId}/history` | Istoric paginat |

Conventii:

- `ETag`/`If-Match` pentru update-urile cu `RowVersion`;
- `Idempotency-Key` obligatoriu la draw si recomandat la operatii create sensibile;
- `ProblemDetails` cu coduri stabile, nu interpretarea mesajului text in Flutter;
- paginare cursor sau page/size pentru history; pentru MVP page/size este suficient;
- OpenAPI este sursa contractului REST si este verificat in CI pentru breaking changes.

`RoundStateResponse` trebuie sa contina numai datele potrivite privitorului:

- status, litera, prompt, timestamps, durata si versiunea starii;
- `candidateCount`, `submittedCount`, `eligibleCount`;
- propria propunere a utilizatorului;
- capabilitati calculate (`canSubmit`, `canManage`, `canDraw`);
- `winningName` numai dupa `Completed`;
- niciodata lista propunerilor sau `SelectedSubmissionId` public.

### 5.8 SignalR si evenimente

Hub: `/hubs/rounds`.

La conectare/client subscription, serverul valideaza membership-ul inainte sa adauge conexiunea in grupurile `project:{id}` si `round:{id}`. Hub-ul nu accepta `ProjectId` drept dovada de acces.

Fiecare eveniment are un envelope comun:

```json
{
  "eventId": "uuid",
  "type": "SpinStarted",
  "occurredAtUtc": "...",
  "roundId": "uuid",
  "stateVersion": 12,
  "payload": {}
}
```

Evenimente v1:

- `RoundChanged`;
- `ParticipationChanged` - doar numere pentru membri; lista nominala se ia din endpointul managerului;
- `SpinStarted` - `startedAtUtc`, `spinEndsAtUtc`, `durationMs`, `animationSeed`, `candidateCount`; fara castigator;
- `DrawCompleted` - `completedAtUtc`, `winningName`;
- `MembershipChanged`/`AccessRevoked`.

Clientul ignora evenimentele cu versiune mai veche. La un salt de versiune, reconectare sau payload necunoscut, reincarca snapshot-ul REST.

## 6. Plan frontend - Flutter Web

### 6.1 Arhitectura aplicatiei

Se foloseste o arhitectura feature-first cu flux unidirectional:

```text
View/widgets -> ViewModel/Controller -> Repository -> REST/SignalR services
```

Structura recomandata:

```text
lib/
  main.dart
  app/
    app.dart
    router.dart
    theme.dart
    bootstrap.dart
  core/
    auth/
    config/
    errors/
    network/
    realtime/
    accessibility/
  features/
    session/
    home/
    project_round/
    manager_dashboard/
    members/
    history/
  shared/
    models/
    widgets/
```

Recomandari tehnice:

- `go_router` pentru URL-uri web, deep links si redirect pe autentificare;
- Riverpod pentru dependency injection si state management (`AsyncNotifier`/providers parametrizati);
- un HTTP client unic, cu parsare `ProblemDetails`, correlation ID, ETag si timeout-uri;
- modele imutabile si serializare JSON generata sau centralizata;
- niciun widget nu apeleaza direct HTTP sau SignalR;
- dependenta SignalR este ascunsa dupa interfata `RoundRealtimeClient`.

### 6.2 Rute si ecrane

```text
/                                      Homepage
/projects/:projectId                   Runda activa / experienta membru
/projects/:projectId/manage            Dashboard manager
/projects/:projectId/members            Membri si invitatii
/projects/:projectId/history            Istoric
```

Login-ul nu necesita o pagina OAuth proprie. In productie, Easy Auth protejeaza inclusiv fisierele statice si redirectioneaza browserul la Entra inainte de bootstrap-ul Flutter. Daca o sesiune expira in timp ce aplicatia este deschisa, UI-ul afiseaza `Session expired`, apoi face navigare completa la `/.auth/login/aad?post_login_redirect_uri=<ruta-curenta>`; un request `fetch` nu urmareste redirectul ca mecanism de autentificare. Logout-ul foloseste endpointul `/.auth/logout` cu redirect inapoi la radacina. La pornire, aplicatia apeleaza `/api/v1/me` pentru profilul local si capabilitati.

### 6.3 State management

Controllere principale:

- `SessionController`: utilizator, autentificare, rol global;
- `ProjectsController`: lista si refresh;
- `ProjectRoundController(projectId)`: snapshot-ul rundei, propria propunere, capabilitati, conexiune live;
- `ManagerRoundController(roundId)`: participare, comenzi Open/Lock/Draw/Cancel;
- `MembersController(projectId)`;
- `HistoryController(projectId)`.

`ProjectRoundController` este punctul de unificare REST + SignalR:

1. incarca snapshot REST;
2. porneste realtime subscription;
3. aplica numai evenimente mai noi;
4. la reconnect face din nou `GET state`;
5. daca realtime cade, activeaza polling limitat;
6. opreste polling-ul imediat ce SignalR revine;
7. nu conserva local un rezultat diferit de snapshot-ul serverului.

Stari UI obligatorii pentru fiecare feature: initial/loading/data/empty/error/forbidden/conflict/offline. Un `409` determina refresh si mesaj contextual; nu se repeta automat o comanda non-idempotenta.

### 6.4 Client REST si contracte

Contractele se tin sincronizate cu OpenAPI. Se poate porni cu servicii Dart scrise explicit, dar inainte de vertical slice-ul Runde trebuie ales unul dintre moduri si blocat prin CI:

- recomandat: generarea unui mic pachet Dart API client din OpenAPI si commit controlat al outputului;
- alternativa: DTO-uri manuale plus teste de contract care deserializarea exemplelor produse de backend.

Evenimentele SignalR au DTO-uri separate si teste de compatibilitate JSON; ele nu sunt acoperite automat de OpenAPI.

### 6.5 Roata si sincronizarea animatiei

Roata este un widget de prezentare, nu un algoritm de selectie.

- segmentele sunt anonime, numerotate/colorate, iar numarul lor este `candidateCount`;
- `animationSeed` determina paleta/rotatiile vizuale, nu rezultatul;
- progresul este calculat din `startedAtUtc`/`spinEndsAtUtc` si timpul curent, nu din momentul primirii evenimentului;
- la refresh in timpul animatiei, snapshot-ul reporneste vizual doar timpul ramas;
- daca timpul a expirat, clientul cere snapshot si asteapta `Completed`; nu inventeaza rezultatul;
- reduced motion inlocuieste rotatia cu un indicator discret si mesaj textual;
- castigatorul este anuntat vizual si prin semantics/live region, cu focus controlat.

### 6.6 Spike SignalR obligatoriu

Ecosistemul Flutter nu are un client Microsoft SignalR oficial echivalent cu cel JavaScript. Inainte de implementarea rotii se face un spike de maximum un task tehnic:

1. Flutter Web se conecteaza same-origin la hub-ul ASP.NET Core 10;
2. autentificarea Easy Auth/cookie functioneaza;
3. negotiate + WebSocket functioneaza prin Azure SignalR Default mode;
4. auto-reconnect, refresh si evenimente JSON functioneaza pe Chrome si Edge;
5. sunt testate restartul App Service si expirarea sesiunii.

Ordinea optiunilor:

1. un client Dart cu suport web demonstrat prin spike, ascuns dupa adapter;
2. daca nu trece criteriile, wrapper Dart JS-interop peste clientul oficial `@microsoft/signalr` pentru Flutter Web, cu scriptul versionat si inclus in artifactul aplicatiei, nu incarcat dintr-un CDN la runtime;
3. fallback temporar SSE sau polling, folosind aceeasi interfata.

Nicio logica de ecran nu trebuie sa importe direct pachetul SignalR ales.

### 6.7 Responsive si accesibilitate

- layout desktop cu navigation rail/sidebar si layout compact pe latimi mici;
- tastatura completa pentru formulare, meniuri si actiuni manager;
- focus vizibil, contrast conform WCAG AA si touch targets suficiente;
- roata nu este singurul purtator de informatie;
- semantics labels pentru stare, progres, erori si castigator;
- respectarea preferintei de reducere a animatiilor;
- testare la zoom 200% si cu screen reader pe fluxul principal.

## 7. Integrarea frontend-backend

### 7.1 Pipeline de build comun

1. CI ruleaza testele backend si frontend.
2. `flutter build web --release` genereaza artefactul web.
3. outputul Flutter este copiat in `FS.Wheel.Api/wwwroot` numai in etapa de publish, nu mentinut duplicat manual in Git.
4. ASP.NET Core serveste static files si fallback-ul SPA la `index.html` doar pentru rute non-`/api` si non-`/hubs`.
5. se produce un singur artifact deployabil pentru App Service.

In Development, Flutter ruleaza pe propriul dev server, iar API-ul separat. Se configureaza explicit proxy/CORS doar pentru origin-ul local cunoscut; productia ramane same-origin.

### 7.2 Versionare si compatibilitate

- REST porneste sub `/api/v1`;
- evenimentele au `type`, `stateVersion` si schema versionata;
- additive changes sunt permise; breaking changes necesita `/v2` sau un nou tip de eveniment;
- Flutter afiseaza o eroare de upgrade controlata daca `/api/version` raporteaza o versiune incompatibila.

### 7.3 Politica de erori

Coduri exemplu:

- `auth.not_project_member` -> 403;
- `round.invalid_state` -> 409;
- `round.concurrency_conflict` -> 409;
- `submission.duplicate_user` -> 409;
- `submission.duplicate_name` -> 409;
- `submission.invalid_letter` -> 422;
- `draw.insufficient_candidates` -> 422;
- `draw.already_started` -> 200 cu snapshot-ul existent pentru aceeasi operatie idempotenta.

UI-ul mapeaza codurile la mesaje localizabile si nu afiseaza stack trace sau mesaj SQL.

## 8. Strategia de testare

### 8.1 Backend

Unit tests:

- normalizare/validare nume;
- state machine si tranzitii ilegale;
- calcul capabilitati/autorizare;
- `DrawService` cu RNG si `TimeProvider` deterministe;
- mapping DTO care demonstreaza ca propunerile altora nu sunt expuse.

Integration tests cu SQL Server real/containerizat:

- indecsi filtrati si constrangerea rundei active;
- soft delete si reinserare;
- `RowVersion`/ETag;
- doua submit-uri identice concurente;
- doua draw-uri concurente si acelasi rezultat persistent;
- execution strategy + retry;
- outbox si recuperarea rundelor ramase in `Spinning`;
- 401/403 si IDOR intre proiecte.

API tests:

- `WebApplicationFactory` cu auth scheme de test;
- snapshot/approval pentru OpenAPI si exemple ProblemDetails;
- payloaduri Easy Auth reprezentative pentru claims.

### 8.2 Flutter

Unit tests:

- repository si parsare ProblemDetails;
- controllere si state transitions;
- merge REST + SignalR, eveniment vechi, gap de versiune si reconnect;
- calculul timpului ramas al animatiei.

Widget tests:

- submit/edit/delete si validari;
- stari loading/empty/error/conflict/forbidden;
- manager actions in functie de capabilitati;
- responsive layout si reduced motion;
- semantics pentru rezultat.

### 8.3 Contract si E2E

- test SignalR backend cu client .NET pentru schema evenimentelor;
- test browser pentru adapterul Flutter ales;
- E2E cu minimum trei contexte de browser: manager si doi membri;
- scenarii: round open, doua submit-uri, dublu Start, animatie comuna, refresh in timpul animatiei, offline/reconnect, rezultat si istoric;
- test explicit ca niciun response/network event anterior `Completed` nu contine numele castigatorului sau propunerile.

## 9. CI/CD si infrastructura Azure

### 9.1 Workflow CI pentru pull request

Backend:

```text
dotnet restore
dotnet format --verify-no-changes
dotnet build --no-restore -c Release
dotnet test --no-build -c Release
```

Frontend:

```text
flutter pub get
dart format --output=none --set-exit-if-changed .
flutter analyze
flutter test
flutter build web --release
```

Gates suplimentare:

- secret scanning/dependency scanning;
- verificarea OpenAPI si contractelor generate;
- build Bicep/lint;
- artifact unic API + Flutter;
- fara deployment din pull request neaprobat.

### 9.2 Bicep

Module:

- resource group scope/config comuna;
- App Service Plan + Linux/Windows Web App conform compatibilitatii organizatiei;
- system-assigned Managed Identity;
- Azure SQL logical server + database;
- Azure SignalR Service in Default mode;
- Application Insights/Log Analytics;
- role assignments si app settings;
- deployment slot `staging` pentru productie;
- alerte de availability, 5xx, dependency failures si cost.

Parametri separati `dev` si `prod`; nume, SKU, regiune, tenant ID si retention sunt parametri, nu valori hardcodate.

### 9.3 Deploy

1. build si teste;
2. publicare artifact;
3. deploy infrastructura dev/staging;
4. aplicare migrari ca job/pas separat, cu identitate si audit;
5. deploy in staging slot;
6. smoke tests: health, auth, SQL, SignalR, static assets;
7. slot swap;
8. verificare telemetry;
9. rollback prin swap inapoi; migrarile trebuie sa fie backward-compatible pentru cel putin o versiune.

## 10. Backlog de implementare pe vertical slices

| Etapa | Backend | Frontend | Criteriu de iesire |
|---|---|---|---|
| 0. ADR + spike | Contract auth, decizii state/draw, hub minimal | Spike SignalR Web si skeleton router/state | Decizii inchise; client realtime ales sau fallback aprobat |
| 1. Repo foundation | Solutie Core/Infrastructure/Api, health, OpenAPI, tests | App shell, tema, router, network layer, test setup | Build/test/analyze trec local si in CI |
| 2. Identity vertical slice | Easy Auth adapter, dev auth, `GET /me`, user upsert | Bootstrap sesiune, redirect login, shell autentificat | Utilizatorul Entra este identificat stabil; externii respinsi |
| 3. Projects | CRUD si resource authorization | Homepage si creare/editare permisa | Utilizatorul vede numai proiectele accesibile |
| 4. Memberships | Invitatii, asociere la login, rol/status, audit | Members screen si feedback erori | Managerul administreaza lista fara acces cross-project |
| 5. Round lifecycle | Create/update/open/lock/cancel, state machine | Dashboard manager si round shell | O runda ajunge corect pana la Locked |
| 6. Submissions | Upsert/delete, normalizare, indecsi, concurenta | Formular membru si propria propunere | Exact o propunere valida; celelalte raman secrete |
| 7. Draw correctness | Tranzactie, RNG, idempotency, audit, outbox, recovery | Start + stari textuale fara animatie finala | Dublu Start produce un singur castigator persistent |
| 8. Realtime + wheel | Hub, grupuri, events, Azure SignalR | Adapter, merge state, wheel, reconnect/polling | Doua browsere vad aceeasi animatie si rezultat |
| 9. History + polish | Istoric paginat, telemetry, rate limits | History, responsive, a11y, toate starile | Flux MVP complet si accesibil |
| 10. Azure + pilot | Bicep, MI SQL/SignalR, slots, runbook | Config build/deploy, smoke E2E | Dev reproductibil; pilot controlat si rollback verificat |

Ordinea in interiorul etapelor 2-9 este verticala: schema -> use case -> endpoint -> autorizare -> client/repository -> controller -> UI -> teste. Nu se construieste tot backend-ul inaintea frontend-ului.

## 11. Definition of Done tehnic pentru fiecare slice

Un slice este terminat numai daca:

- criteriile functionale si de confidentialitate sunt demonstrate;
- contractul API/event este documentat si compatibil;
- exista teste proportionale cu riscul;
- `dotnet build/test` si `flutter analyze/test` trec;
- loading/empty/error/forbidden/conflict sunt tratate;
- logurile nu contin propuneri, tokenuri sau secrete;
- autorizarea este verificata server-side, inclusiv test negativ cross-project;
- documentatia de rulare/configurare este actualizata;
- nu exista migrari sau modificari Azure aplicate implicit la pornirea productiei.

## 12. Riscuri tehnice prioritizate

1. **Client SignalR Flutter Web** - risc ridicat; se inchide prin spike si adapter in etapa 0.
2. **Finalizarea dupa timer/restart** - risc ridicat; se rezolva cu timestamps persistente, worker idempotent, reconciliere la `GET state` si outbox.
3. **Concurenta la draw** - risc ridicat; SQL transaction, unique audit, RowVersion, idempotency si teste paralele.
4. **Scurgerea propunerilor** - risc ridicat; DTO-uri dedicate, projection, log redaction si teste asupra payloadurilor/network events.
5. **Diferente claims local/App Service** - risc mediu; un singur identity adapter si fixtures din payloaduri reale anonimizate.
6. **Revocarea membership-ului pe conexiuni live** - risc mediu; AccessRevoked + eliminare din grup/deconectare, cu decizie explicita pentru scale-out.
7. **Drift contract Flutter/API** - risc mediu; OpenAPI/event schemas si gate CI.
8. **Cost Azure pentru volum mic** - risc mediu; SKU-uri mici in dev, alerte de cost si reevaluarea necesitatii Azure SignalR dupa pilot.

## 13. Primele trei task-uri executabile

### Task 1 - Igienizare si foundation

- pastreaza proiectele existente;
- adauga `.gitignore` root pentru .NET/Flutter/IDE;
- elimina din aria de versionare numai artefactele generate, fara a sterge codul utilizatorului;
- restructureaza backend-ul in Api/Core/Infrastructure/tests;
- elimina sample-urile WeatherForecast/counter;
- adauga health, version, app shell, router, state management, CI si README;
- criteriu: ambele proiecte compileaza si testele implicite trec.

### Task 2 - Spike autentificare + SignalR

- hub minimal autorizat;
- dev auth si contract Easy Auth;
- ecran Flutter minimal care afiseaza `/me` si primeste un eveniment;
- test local si Azure dev cu Chrome/Edge, reconnect si refresh;
- criteriu: ADR cu clientul ales si dovada scenariilor, sau fallback documentat.

### Task 3 - Identity vertical slice

- model `User`, migrare, upsert dupa claims si `/api/v1/me`;
- resource authorization foundation;
- `SessionController` Flutter, login/logout redirect si shell autentificat;
- teste pentru tenant gresit, Object ID stabil si e-mail schimbat;
- criteriu: identity functioneaza end-to-end fara tokenuri gestionate de Flutter.

## 14. Referinte tehnice verificate

- [.NET support policy - .NET 10 este LTS](https://dotnet.microsoft.com/en-us/platform/support/policy)
- [Flutter - Guide to app architecture](https://docs.flutter.dev/app-architecture/guide)
- [Flutter - Navigation and routing](https://docs.flutter.dev/ui/navigation)
- [Azure App Service authentication and authorization](https://learn.microsoft.com/en-gb/azure/app-service/overview-authentication-authorization)
- [Azure SignalR Service modes](https://learn.microsoft.com/en-us/azure/azure-signalr/concept-service-mode)
- [ASP.NET Core SignalR authentication and authorization](https://learn.microsoft.com/en-us/aspnet/core/signalr/authn-and-authz?view=aspnetcore-10.0)
- [EF Core optimistic concurrency](https://learn.microsoft.com/en-us/ef/core/saving/concurrency)
- [EF Core transactions](https://learn.microsoft.com/en-us/ef/core/saving/transactions)
- [EF Core connection resiliency](https://learn.microsoft.com/en-us/ef/core/miscellaneous/connection-resiliency)
- [App Service to Azure SQL with Managed Identity](https://learn.microsoft.com/en-us/azure/app-service/tutorial-connect-msi-sql-database)
