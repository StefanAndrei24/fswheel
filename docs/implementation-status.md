# Release Name Wheel - implementation status

## Cum se folosește

Acest fișier este jurnalul scurt și actual al implementării. Se actualizează la finalul fiecărui pas din `docs/plan-executie-implementare.md`. Planul descrie ce trebuie făcut; acest fișier descrie ce este adevărat acum.

## Stare curentă

- Țintă activă: management complet al conturilor și accesului, conform ADR 0004; găzduirea finală este Azure App Service.
- Status general: fluxuri de conturi SQL, roluri și invitații implementate; validare pe baza nouă AccountsV2.
- Ultima actualizare: `2026-10-24`.
- Următorul pas: validarea utilizatorului pe AccountsV2. Deploymentul Azure App Service prin Azure DevOps rămâne la final.
- Gate-urile vechi nu mai condiționează publicarea; planul inițial este păstrat ca istoric.

## Situația repository-ului la inițializare

- Branch: `master`
- `API/` există și conține starterul ASP.NET Core pe `net10.0`.
- `FE/wheel/` există și conține starterul Flutter Web.
- `API/`, `FE/` și `docs/` sunt în prezent neversionate în Git.
- Există artefacte locale `.vs`, `obj`, `.dart_tool` și build care trebuie tratate la Pasul 1.
- Nu a fost implementată încă funcționalitate de business.
- Azure/deployment este amânat până după Gate 4.

## Pași

| Pas | Status | Rezultat/observații |
|---|---|---|
| 0. Decizii MVP | Completed | ADR 0001 acceptat |
| 1. Repository | Completed | Startere curate; baseline .NET și Flutter verde |
| 2. Backend foundation | Completed | Api/Core/Infrastructure + două proiecte de teste |
| 3. Flutter foundation | Completed | App shell, routing, Riverpod, HTTP/ProblemDetails și stări UI comune |
| 4. SQL local | Completed | SQL Server Compose/LocalDB, EF Core, baseline migration și DB readiness |
| 5. Realtime spike | Completed | `signalr_netcore` 1.4.4 acceptat; matricea Chrome/Edge a trecut integral |
| 6. Domain/schema | Completed | Entități Core, mapări EF explicite, migrare și constrângeri validate pe SQL Server |
| 7. Identity | Completed | Identitate stabilă, auth local protejat, `/api/v1/me` și bootstrap Flutter |
| 8. Product Spaces | Completed | CRUD administrativ, autorizare pe resursă, ETag, audit și Home Flutter |
| 9. Memberships | Completed | Invitații, asociere la login, roluri, revocare logică, audit și Members Flutter |
| 10. Rounds | Completed | State machine Draft/Open/Locked/Cancelled, ETag, audit și dashboard Flutter |
| 11. Submissions | Completed | Gate 2 atins; flux local end-to-end validat |
| 12. Draw | Completed | Extragere autoritară, idempotentă și persistentă; câștigător privat până la finalizare |
| 13. State/history | Completed | Snapshot autoritar versionat, istoric paginat și History Flutter validate end-to-end |
| 14–18. Planul inițial | Superseded | Înlocuit de ADR 0003; nu reprezintă lucru restant obligatoriu |
| Login intern | Completed | Conturi SQL, sign up Member/Manager, bootstrap admin, resetare și schimbare de parolă, antiforgery și limitarea încercărilor |
| Actualizări și roată | Completed | Polling REST la 3 secunde, roată cu segmente anonime și reduced motion; refresh pe baza timpilor serverului |
| Flux repetabil | Completed | După Completed, managerul poate crea runda următoare cu litera sugerată |
| Pachet și runbook | Completed | Flutter + API în același host, script SQL idempotent și ghid de conturi/instalare |
| Instalare pe serverul intern | Pending | Necesită serverul, SQL-ul, adresa și bindingul HTTPS |

## Decizii active

- Backend autoritar; Flutter este client de prezentare.
- REST snapshot autoritar; ecranele rundei folosesc polling simplu, activ doar cât sunt vizibile și utilizatorul este autentificat.
- Interfața și API-ul se publică împreună, din aceeași origine HTTPS.
- Login cu email/parolă; conturi SQL administrate în UI, conform ADR 0004. Comanda `--add-user` este eliminată.
- ADR 0003 înlocuiește cerințele anterioare de Entra, SignalR business și Azure.

## Verificări cunoscute

- `dotnet format --verify-no-changes`: passed.
- `dotnet build -c Release`: passed, 0 warnings, 0 errors.
- `dotnet test --solution API/FS.Wheel.slnx --configuration Release --no-build`: passed, 113 tests.
- `dotnet-ef migrations has-pending-model-changes`: passed, no changes pending.
- `dart format --set-exit-if-changed`: passed.
- `flutter analyze`: passed, no issues.
- `flutter test`: passed, 62 tests.
- `flutter build web --release`: passed.

## Probleme/blocaje cunoscute

- Niciun blocaj tehnic confirmat.
- Docker CLI nu este instalat pe stația curentă; `compose.yaml` este documentat, iar implementarea a fost validată integral cu SQL Server LocalDB.
- `signalr_netcore` 1.4.4 este acceptat prin ADR 0002 după trecerea matricei reale în Chrome și Edge.
- Vechiul director local `API/FS.Wheel.API` poate conține numai artefacte generate ignorate; sursele active sunt exclusiv în `API/src` și `API/tests`.

## Formatul actualizării după un pas

La fiecare actualizare, înlocuiește secțiunile relevante și adaugă o intrare scurtă mai jos:

```text
Data:
Pas finalizat:
Fișiere principale modificate:
Ce funcționează:
Teste/comenzi și rezultat:
Decizii/abateri:
Probleme cunoscute:
Următorul pas exact:
```

## Jurnal

### 2026-10-24 - Conturi și invitații AccountsV2

- Planul de management al conturilor confirmat de utilizator este implementat în arhitectura existentă.
- Conturi SQL cu email unic, bootstrap administrator configurat la prima pornire, schimbare obligatorie a parolei, sign up Member/Manager și administrare în UI.
- Domeniul permis este exact `foundationsoft.com`; fără Microsoft/AD/B2C, SMTP sau verificare prin email.
- Managerii văd numai propriile spații și pot participa la propriile runde. Membrii văd spațiile numai după Accept; Decline și revocarea sunt persistente și permit reinvitare.
- Promovarea retrage participarea în alte spații; retrogradarea cere arhivarea spațiilor. Administratorul unic este protejat; parolele/rolurile/dezactivarea invalidează sesiunile.
- Baze noi: `FSWheel_AccountsV2` pentru UI și `FSWheel_AccountsV2_IntegrationTests` pentru testele automate; nu s-a resetat nicio bază anterioară.
- Verificări: 113 teste backend, 62 Flutter, builduri Release și analiză statică. Ghid: `docs/accounts-and-access.md`.
- Validare reală Chrome pe instanța Production de test: bootstrap și schimbare obligatorie de parolă, Accounts, sign up Member, invitație primită înainte de înregistrare, Accept, afișarea managerului pe Home, propunere din UI, extragere cu participarea managerului și rezultat Atlas persistent după refresh.
- Deploymentul rămâne amânat. Ținta stabilită este Azure App Service prin Azure DevOps; nicio publicare Azure nu a fost executată.

### 2026-10-24 - Finalizare pentru găzduire internă

- Scope redus conform cererii utilizatorului; arhitectura Flutter/ASP.NET Core/SQL Server este păstrată.
- Loginul folosește conturi configurate în fișierul privat al gazdei, hash-uri `PasswordHasher`, sesiuni cookie de opt ore și logout real. Formularele folosesc antiforgery, iar loginul este limitat la 10 încercări/minut/IP.
- Comanda `--add-user` creează/resetează conturi cu ID stabil, fără stocarea parolelor în clar sau adăugarea unei interfețe noi de administrare.
- Pollingul pe pagina rundei și pe dashboard preia schimbările altor participanți. Snapshot-urile vechi sunt ignorate, iar cererile sunt oprite când pagina nu mai este vizibilă. La o întrerupere temporară este păstrat ultimul snapshot și se reîncearcă.
- Roata prezintă segmente anonime și progres calculat din timpii serverului; respectă reduced motion și afișează textual rezultatul. Datele din sumar sunt afișate în fusul local al browserului.
- Workerul de finalizare rulează și în Production. Rezultatul rămâne autoritar și persistent; animația nu selectează câștigătorul.
- Validare Chrome pe pachetul publicat, HTTPS, mediu Production și bază separată `FSWheel_InternalSmoke`: login, creare proiect, descoperirea prin polling a rundei și a două propuneri trimise prin API cu sesiuni cookie distincte, pornirea extragerii din UI, roată, refresh și History cu rezultatul `Atlas`.
- Corectată lipsa butonului de creare a rundei următoare după Completed; testul widget verifică folosirea literei sugerate.
- `scripts/Publish-Internal.ps1` construiește un singur pachet cu frontend, API și SQL de migrare. Instalarea este descrisă în `docs/internal-hosting.md`.
- Publicarea pe serverul intern nu a fost efectuată; nu a fost furnizată o gazdă/adresă de instalare.
- Pachet final `artifacts/FsWheel-internal.zip`, cu resurse Flutter locale și instrucțiuni `INSTALL.md`; verificat să nu includă configurația conturilor de test sau certificate private. După restartul hostului, loginul cu participantul a afișat același câștigător și numai propunerea proprie, fără comenzile de manager; consola browserului nu a raportat erori.

### 2026-09-19 - Pasul 13 finalizat

- Snapshot-ul `GET /api/v1/rounds/{roundId}/state` include acum runda, `stateVersion`, candidate/submitted/eligible counts, propunerea proprie și capabilitățile calculate `canSubmit`, `canManage` și `canDraw`.
- `stateVersion` este persistent și monoton per rundă; avansează pentru tranzițiile rundei, draw, propuneri și schimbările de membership relevante. Incrementările asociate propunerilor sunt atomice și nu introduc conflicte false între submit-uri concurente.
- Contractul nu expune `SelectedSubmissionId`, propunerile altor utilizatori sau detaliile `DrawAudit`; `winningName` rămâne disponibil numai după `Completed`.
- API-ul expune istoricul rundelor completate prin `GET /api/v1/projects/{projectId}/history`, ordonat descrescător și paginat prin `page/pageSize`, cu maximum 100 elemente pe pagină.
- Istoricul proiectează numai câștigătorul persistent și numărul auditat de candidați; testele verifică explicit absența propunerii necâștigătoare și a identificatorilor interni.
- OpenAPI este disponibil în Development și Testing, iar testul de contract validează ruta de history, schema snapshot-ului și absența `SelectedSubmissionId`.
- Flutter ignoră snapshot-urile mai vechi pe baza `stateVersion`, are repository/controller dedicat pentru istoric, ecran cu empty/offline/forbidden/error, paginare și navigare din Project Round și Manager Dashboard.
- Validarea reală în Chrome a confirmat History cu `Round 2 · Borealis Prime`, doi candidați, pagina 1/1 și navigare funcțională din dashboard; API-ul local confirmă același rezultat și aceeași versiune persistentă.
- Migrarea `AddRoundStateVersion` a fost aplicată local, iar verificările cumulative trec: 93/93 teste backend, 53/53 teste Flutter, builduri Release și model EF fără schimbări restante.
- Următorul pas exact este Pasul 14: integrarea realtime business.

### 2026-09-19 - Pasul 12 finalizat

- API-ul expune `POST /api/v1/rounds/{roundId}/draw`, protejat prin rol de manager, `If-Match` și `Idempotency-Key`; sunt necesare minimum două propuneri active.
- Candidații sunt ordonați stabil, iar selecția folosește un index generat criptografic pe server. Runda `Spinning`, propunerea selectată, `DrawAudit`, rezultatul idempotent și auditul operației sunt persistate într-o singură tranzacție serializabilă înainte de răspuns.
- Repetarea aceleiași chei întoarce rezultatul original; cheile concurente diferite, ETag-ul vechi și o a doua extragere sunt respinse fără dublarea extragerii.
- Numele selectat rămâne ascuns în timpul animației. Workerul local finalizează rundele ajunse la termen, iar endpointurile de citire reconciliază defensiv o rundă expirată după restart; câștigătorul este expus numai în starea `Completed`.
- Flutter generează cheia idempotentă, cere confirmare înainte de extragere, afișează numărătoarea inversă pe baza timpilor serverului și reîncarcă snapshot-ul autoritar pentru rezultat.
- Validarea reală în Chrome a confirmat Round 2 cu doi candidați, tranziția până la `Completed`, afișarea câștigătorului `Borealis Prime` și persistența rezultatului după reîncărcarea completă a paginii.
- Verificările cumulative trec: format și build .NET Release fără warnings/errors, 91/91 teste backend, model EF fără schimbări restante, analiză Flutter fără issues, 51/51 teste Flutter și build Flutter Web Release.
- Următorul pas exact este Pasul 13: stare și istoric.

### 2026-09-19 - Pasul 11 finalizat

- API-ul expune citirea propriei propuneri, create/edit prin `PUT`, soft-delete și sumarul de participare pentru manager; contractul managerului conține numai identitate, rol și `HasSubmitted`, niciodată textul propunerii.
- Normalizarea server-side aplică NFC, comprimă whitespace, validează 2-40 grapheme, caracterele Unicode permise și litera obligatorie; unicitatea numelui normalizat și o singură propunere activă per utilizator/rundă sunt garantate de SQL Server.
- Editarea trimite `existingSubmissionId`; astfel, două create-uri concurente produc exact un succes și `409 submission.duplicate_user`, fără ca a doua cerere să fie interpretată ca editare.
- Create/edit/delete verifică membership-ul activ și starea `Open` în aceeași tranzacție și scriu audit fără numele propus în metadata.
- Flutter afișează exclusiv propunerea utilizatorului, permite create/edit/delete cu validare locală și devine read-only cu motiv explicit după închiderea rundei; dashboardul managerului afișează conturi și statusuri Submitted/Waiting.
- Validarea reală în Chrome a confirmat fluxul membership activ -> Round 2 Open -> create/edit propunere -> manager `1/1 Submitted`, `Candidates in draw: 1`, fără expunerea textului propunerii în sumar.
- Verificările cumulative trec: format și build .NET Release fără warnings/errors, 81/81 teste backend, model EF fără schimbări restante, analiză Flutter fără issues, 47/47 teste Flutter și build Flutter Web Release.
- Gate 2 este atins. Următorul pas exact este Pasul 12: extragerea corectă, fără realtime.

### 2026-09-19 - Pasul 10 finalizat

- `ReleaseRound` implementează metode explicite pentru configure/open/lock/cancel; setterul statusului rămâne privat, iar tranzițiile ilegale aruncă `RoundStateTransitionException`.
- API-ul expune current overview, create, state, configure, open, lock și cancel; citirea cere acces în proiect, iar mutațiile cer manager activ sau `SystemAdmin`.
- Toate configurările și tranzițiile folosesc `RowVersion`/ETag și `If-Match`; conflictele concurente răspund cu `409 round.concurrency_conflict`, iar tranzițiile invalide cu `409 round.invalid_state`.
- Indexul SQL existent garantează o singură rundă activă per proiect; două creări concurente au fost validate și produc exact un succes și un conflict.
- Secvența rundei este calculată server-side, iar sugestia literei avansează fără wrap automat: după `Z` API-ul întoarce `null` și UI-ul cere alegerea explicită.
- Operațiile create/configure/open/lock/cancel scriu evenimente de audit asociate rundei.
- Project Round Flutter afișează snapshot-ul pentru membri, iar Manager Dashboard oferă numai capabilitățile returnate de API, formular de configurare și confirmări pentru Lock/Cancel.
- Validarea reală în Chrome a confirmat fluxul create/configure/open/lock, afișarea promptului și a timestampurilor, ascunderea acțiunilor nepermise și absența erorilor în consola browserului. Runda locală `Round 1` din proiectul de test a rămas `Locked` pentru inspecție.
- Verificările cumulative trec: format și build .NET Release fără warnings/errors, 69/69 teste backend, model EF fără schimbări restante, analiză Flutter fără issues, 40/40 teste Flutter și build Flutter Web Release.
- Următorul pas exact este Pasul 11: Propunerile.

### 2026-09-19 - Pasul 9 finalizat

- API-ul expune list/add/change role/revoke prin `/api/v1/projects/{projectId}/members`; controllerul folosește serviciul Core/Infrastructure și autorizarea existentă pe resursa Product Space.
- Numai managerii activi ai proiectului și `SystemAdmin` pot administra lista; accesul cross-project este mascat cu 404, inclusiv când un membership ID din alt proiect este trimis pe ruta proiectului curent.
- E-mailurile de invitație sunt validate și normalizate server-side; duplicatele active/pending după identitate sau e-mail răspund cu `409 membership.duplicate`.
- Prima autentificare asociază invitațiile pending cu identitatea stabilă `TenantId + EntraObjectId`; e-mailul rămâne doar mecanismul inițial de asociere.
- Schimbarea rolului acceptă exclusiv `Member`/`Manager`; rolurile globale nu pot fi acordate prin endpointul de proiect.
- Revocarea setează statusul `Revoked`, păstrează istoricul și scrie audit pentru add/role change/revoke în aceeași operație de persistență.
- Contractul intern `MembershipChanged` și publisherul no-op pregătesc integrarea SignalR ulterioară fără a lega pasul curent de transport.
- Ecranul Flutter Members afișează separat stările Active/Pending și oferă invite, schimbare de rol și revocare cu confirmare; tratează loading, empty, forbidden, offline, error și duplicate conflict.
- Verificările cumulative trec: format și build .NET Release fără warnings/errors, 48/48 teste backend, model EF fără schimbări restante, analiză Flutter fără issues, 32/32 teste Flutter și build Flutter Web Release.
- Următorul pas exact este Pasul 10: Lifecycle-ul rundei.

### 2026-08-30 - Pasul 8 finalizat

- API-ul expune create/list/get/rename/archive prin `/api/v1/projects`; controllerul rămâne separat de `DbContext`, iar use case-urile sunt implementate prin interfețe Core și servicii Infrastructure.
- Numele sunt normalizate server-side la 3-120 caractere, slug-ul ASCII este generat unic la creare și rămâne stabil la redenumire.
- Numai `SystemAdmin` poate crea; lista și detaliul includ exclusiv proiectele accesibile prin rol global sau membership activ și expun capabilități explicite pentru UI.
- Un authorization handler pe resursa Product Space verifică read/manage, iar accesul nepermis răspunde 404 pentru a nu confirma existența unui proiect din afara scope-ului utilizatorului.
- `PATCH` cere `If-Match`; un ETag vechi produce `409 project.concurrency_conflict` cu versiunea curentă, iar Flutter face refresh controlat înainte de a informa utilizatorul.
- Crearea, redenumirea și arhivarea scriu `AuditEvent` în aceeași operație de persistență cu modificarea administrativă.
- Home Flutter acoperă loading, empty, data, forbidden, offline și error; cardurile navighează la proiect, iar create/rename/archive apar numai când capabilitățile API permit.
- Validarea reală în Chrome a confirmat starea goală, crearea, slug-ul, redenumirea cu ETag, confirmarea de arhivare și navigarea din card; profilul local `member` a primit zero proiecte și `canCreate: false`.
- Verificările cumulative trec: build .NET fără warnings/errors, 40/40 teste backend, 25/25 teste Flutter și build Flutter Web Release.
- Următorul pas exact este Pasul 9: Memberships și invitații.

### 2026-08-30 - Pasul 7 finalizat

- Core expune `ICurrentUser` și `IUserSessionService`, fără dependențe HTTP sau de infrastructură.
- Identitatea persistentă este rezolvată exclusiv prin perechea stabilă `TenantId + EntraObjectId`; schimbarea adresei de email actualizează profilul existent și nu creează alt utilizator.
- La primul login sunt activate toate invitațiile pending care corespund emailului normalizat, iar endpointul autorizat `GET /api/v1/me` întoarce profilul curent.
- Auth-ul local definește utilizatorii `admin` și `member`, permite testarea explicită a stării anonymous și oprește pornirea aplicației dacă este activat în afara mediului `Development`.
- Politica `SameTenant` respinge un tenant diferit, iar schema de test permite integrarea deterministă fără a relaxa configurația de producție.
- Flutter încarcă `/api/v1/me` înaintea rutelor protejate și afișează distinct loading, session expired, forbidden, offline, error și signed out; logout-ul rămâne intenționat placeholder până la integrarea Entra.
- Validarea reală în Chrome a confirmat afișarea profilului `Release Wheel Admin`, tranziția la `Signed out` și reîncărcarea sesiunii locale.
- Verificările cumulative trec: build .NET fără warnings/errors, 32/32 teste backend, 19/19 teste Flutter și build Flutter Web Release.
- Următorul pas exact este Pasul 8: Product Spaces.

### 2026-08-30 - Pasul 6 finalizat

- Core conține entitățile `User`, `ProductSpace`, `ProjectMembership`, `ReleaseRound`, `Submission`, `DrawAudit`, `AuditEvent` și `IdempotencyRecord`, fără dependențe de EF sau DTO-uri API.
- Au fost definite rolurile globale/per proiect, statusurile membership-ului, stările rundei și statusul intern de idempotency, cu valori numerice stabile pentru persistență.
- Constructorii protejează invarianta UTC, identificatorii obligatorii, litera `A-Z`, durata animației 1-15 secunde și consistența membership/draw audit.
- Toate mapările EF declară explicit lungimi, Unicode, precizie temporală și `DeleteBehavior.Restrict`; `ProductSpace` și `ReleaseRound` folosesc SQL Server `rowversion`.
- Migrarea `InitialDomainSchema` creează cele opt tabele, check constraints, unicitatea identității Entra și a idempotency key, plus indecși filtrați pentru membership și submissions active.
- O singură rundă activă per Product Space este garantată de indexul unic filtrat `UX_ReleaseRounds_OneActivePerProductSpace` pe `ProductSpaceId` pentru statusurile Draft-Spinning.
- Testele SQL Server demonstrează crearea de la zero, schema/indexurile, soft-delete + reinserare, runda activă unică, duplicatele respinse și conflictul real de `rowversion`.
- Migrarea a fost aplicată bazei locale `FSWheel`, iar EF raportează zero model changes restante.
- Verificările cumulative trec: build .NET fără warnings/errors, 27/27 teste backend, 13/13 teste Flutter și build Flutter Web Release.
- Următorul pas exact este Pasul 7: identity vertical slice.

### 2026-08-30 - Pasul 5 finalizat

- Integrarea nativă de browser a fost activată, iar aplicația a fost validată separat în Google Chrome și Microsoft Edge.
- În ambele browsere, negotiate a reușit și conexiunea a folosit WebSocket.
- Două taburi au primit același eveniment, iar tabul reîncărcat s-a reconectat și a primit evenimentul următor.
- La oprirea backend-ului, UI-ul a intrat în `reconnecting`; după restart a revenit în `connected` fără refresh, iar broadcast-ul a continuat în ambele taburi.
- Deconectarea/reconectarea manuală a funcționat, iar părăsirea rutei a închis conexiunea observată în logul backend.
- ADR 0002 este `Accepted`; fallback-ul JS-interop rămâne documentat, dar nu este necesar pentru MVP.
- Următorul pas exact este Pasul 6: modelul de domeniu și schema inițială.

### 2026-08-30 - Pasul 5 implementat, browser gate pending

- Backend-ul expune numai în Development/Testing hub-ul `/hubs/development` și endpointul de publicare a unui eveniment sintetic separat de business events.
- Testele backend confirmă negotiate cu WebSockets și contractul endpointului de publicare.
- Flutter definește `RoundRealtimeClient` înaintea implementării și izolează `signalr_netcore` în wrapperul core.
- Adaptorul acoperă negotiate + WebSocket, receive, stările reconnecting/connected/disconnected și stop/dispose.
- Ruta `/development/realtime` oferă un probe manual cu connect, disconnect, publish, status și contor de evenimente.
- ADR 0002 este `Proposed`; include dovezile automate, matricea browser obligatorie și fallback-ul JS-interop peste clientul oficial Microsoft.
- Build-ul Release backend trece fără warnings/errors; toate cele 9 teste backend și cele 13 teste Flutter trec; build-ul Flutter Web Release trece.
- Browser-control nu a găsit Chrome, Edge sau browser in-app conectat, deci Pasul 5 nu este marcat Completed.
- Următorul pas exact este conectarea unui browser și executarea matricei din `docs/adr/0002-flutter-signalr-client.md`.

### 2026-08-30 - Pasul 4 finalizat

- A fost adăugat SQL Server 2022 Developer prin `compose.yaml`, cu parola furnizată numai prin `.env` local ignorat de Git.
- SQL Server LocalDB este fallback-ul Windows și a fost folosit pentru validarea efectivă pe stația curentă, unde Docker nu este instalat.
- Infrastructure configurează EF Core SQL Server 10.0.11 și retry pentru erori tranzitorii.
- Connection string-ul `Wheel` este obligatoriu și vine din configurație externă; repository-ul nu conține parole sau connection string-uri personale.
- Tool-ul local `dotnet-ef` este fixat la 10.0.11, iar migrarea goală `Baseline` a fost generată, aplicată și verificată fără model changes restante.
- Readiness folosește `AddDbContextCheck<WheelDbContext>` și verifică SQL Server; liveness rămâne independent de bază.
- Integration tests folosesc SQL Server real: LocalDB implicit pe Windows sau `FSWHEEL_TEST_SQL_CONNECTION_STRING` pentru Docker/alte platforme; EF InMemory nu este folosit.
- API-ul pornit local a răspuns `200 Healthy` pentru `/health/live` și `/health/ready`; readiness a executat cu succes `SELECT 1`.
- Build-ul Release trece fără warnings/errors, toate cele 7 teste backend și cele 9 teste Flutter trec, iar build-ul web Release rămâne verde.
- Următorul pas este Pasul 5: spike realtime pentru Flutter Web și ADR-ul alegerii clientului SignalR.

### 2026-08-30 - Pasul 3 finalizat

- Flutter este organizat în limitele `app`, `core`, `features` și `shared`.
- App shell-ul folosește Material 3, Riverpod și `go_router` cu URL-uri web curate.
- Rutele Home, Project/Round, Manager, Members și History acceptă navigare directă și au teste dedicate.
- Configurarea `API_BASE_URL` permite override local; în lipsa lui, clientul folosește originea browserului, inclusiv de pe un deep link.
- Unicul client HTTP este injectat prin Riverpod, parsează JSON și `ProblemDetails`, propagă `ETag` și separă erorile de rețea.
- Modelele comune acoperă stările initial/loading/data/empty/error/forbidden/conflict/offline.
- UI-ul din `features` și `shared` nu importă și nu apelează direct pachetul HTTP.
- `dart format`, `flutter analyze`, toate cele 9 teste și build-ul web Release trec.
- Verificările cumulative backend rămân verzi: build fără warnings și toate cele 6 teste trec.
- Următorul pas este Pasul 4: runtime SQL Server local, EF Core și migrări.

### 2026-08-30 - Pasul 2 finalizat

- Backend-ul a fost stabilizat în proiectele Api, Core și Infrastructure, plus UnitTests și IntegrationTests.
- Dependency direction este verificată prin test: Core nu referă Api sau Infrastructure.
- Au fost adăugate `/health/live`, `/health/ready` și `/api/v1/version`.
- ProblemDetails include contractele comune `code` și `traceId`.
- Middleware-ul de correlation ID propagă `X-Correlation-ID` și creează logging scope.
- HTTP logging exclude headerele și body-urile, reducând riscul de a loga date sensibile.
- .NET 10 folosește Microsoft Testing Platform configurat în `global.json`.
- Build-ul Release trece cu 0 warnings/0 errors; toate cele 6 teste backend trec.
- Verificările cumulative Flutter continuă să treacă.
- Următorul pas este Pasul 3: fundația Flutter Web.

### 2026-08-30 - Pasul 1 finalizat

- Au fost adăugate regulile root pentru Git, editor și analiză .NET.
- SDK-ul a fost fixat la .NET 10.0.400 cu roll-forward controlat.
- Sample-urile WeatherForecast și Flutter counter au fost eliminate.
- Flutter afișează un shell minim Release Name Wheel și are un widget smoke test.
- README-ul root documentează comenzile locale și amânarea Azure până după Gate 4.
- Build-ul Release .NET și toate verificările Flutter trec.
- Artefactele `.vs`, `bin`, `obj`, `.dart_tool`, `build` și IDE sunt ignorate corect.
- Următorul pas este Pasul 2: fundația backend.

### 2026-08-30 - Pasul 0 finalizat

- A fost acceptat ADR 0001 cu deciziile funcționale pentru MVP-ul local.
- Retenția finală și deciziile organizaționale/Azure au rămas explicit amânate.
- Nu a fost modificat codul aplicației în acest pas.
- Următorul pas este Pasul 1: igienizarea și stabilizarea repository-ului.

### 2026-08-30 - Plan operațional inițializat

- Au fost create planul de execuție și jurnalul de stare.
- Nu a fost modificat codul aplicației.
- Următorul pas este Pasul 0: ADR-ul cu deciziile MVP.
