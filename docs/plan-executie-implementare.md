# Release Name Wheel - plan de execuție pas cu pas

> Actualizare 2026-10-24: ținta activă este găzduirea web internă cu login simplu și polling REST, fără extinderea arhitecturii. ADR 0003 înlocuiește cerințele de realtime business, Entra și Azure din acest plan. Pentru finalizare și instalare, vezi `docs/implementation-status.md` și `docs/internal-hosting.md`.

## 1. Rolul acestui document

Acesta este planul operațional folosit pentru implementare. El transformă specificația de produs și planul tehnic în task-uri mici, ordonate și verificabile.

Documentele proiectului au următoarele roluri:

1. `release-name-wheel-specificatie-si-plan-implementare.docx` - cerințe de produs și limitele MVP-ului;
2. `docs/plan-tehnic-implementare.md` - arhitectură, contracte și decizii tehnice;
3. `docs/plan-executie-implementare.md` - ordinea efectivă de lucru;
4. `docs/implementation-status.md` - starea vie a implementării, actualizată după fiecare pas;
5. `docs/adr/` - decizii aprobate care pot clarifica sau înlocui punctual planul.

Dacă apar contradicții, ordinea de prioritate este:

```text
decizie explicită nouă a utilizatorului
  -> ADR aprobat
  -> specificația de produs
  -> planul tehnic
  -> planul de execuție
  -> implementarea existentă
```

Azure, Bicep și deployment-ul sunt păstrate la final. Până la Gate 4 aplicația trebuie să funcționeze local, inclusiv cu mai multe sesiuni de browser.

## 2. Reguli globale care nu trebuie pierdute

Aceste reguli se verifică la fiecare task, indiferent de feature:

1. Backend-ul este singura sursă de adevăr pentru identitate, autorizare, starea rundei și câștigător.
2. Flutter nu decide câștigătorul și nu deduce permisiuni doar din elementele vizibile în UI.
3. Înainte de `Completed`, niciun DTO, eveniment SignalR, log sau mesaj de eroare nu expune propunerile altor utilizatori ori câștigătorul.
4. Identitatea stabilă este `TenantId + EntraObjectId`; e-mailul este atribut modificabil și mecanism de asociere a invitației.
5. Există maximum o rundă activă per Product Space.
6. Există maximum o propunere activă per utilizator/rundă și un nume normalizat unic per rundă.
7. Extragerea este server-side, tranzacțională, idempotentă și sigură la cereri concurente.
8. `SelectedSubmissionId` se persistă înainte de notificarea realtime și nu se recalculează.
9. REST snapshot-ul este autoritar; evenimentele SignalR accelerează actualizarea, dar pot fi pierdute, duplicate sau recepționate în altă ordine.
10. Clientul se resincronizează prin REST la pornire, refresh, reconnect, versiune lipsă sau conflict.
11. Toate momentele sunt UTC și provin din `TimeProvider` pe backend.
12. Propunerile, tokenurile și secretele nu sunt scrise în loguri.
13. Auth-ul local este disponibil exclusiv în `Development` și aplicația trebuie să refuze o configurare nesigură în alte medii.
14. Migrările bazei de date nu se aplică automat la pornirea producției.
15. Nu se începe Azure/deployment înainte ca Gate 4 să fie trecut.

## 3. Protocolul de lucru pentru fiecare pas

### 3.1 Înainte de modificări

Pentru fiecare pas, agentul trebuie să:

1. citească acest plan și `docs/implementation-status.md`;
2. inspecteze `git status` și să păstreze toate schimbările utilizatorului;
3. inspecteze fișierele afectate, fără să presupună că repository-ul este neschimbat;
4. confirme că pasul anterior și gate-ul necesar sunt finalizate;
5. identifice explicit regulile globale relevante pentru task;
6. limiteze schimbările la scopul pasului curent.

### 3.2 În timpul implementării

- Se implementează un singur pas sau subpas clar delimitat.
- Pentru logică riscantă se scriu testele înainte sau simultan cu implementarea.
- Nu se adaugă abstracții fără consumator real în pasul curent sau în următorul pas sigur.
- Nu se mută la pasul următor pentru a ascunde un test care eșuează.
- Orice abatere de la plan se consemnează în status și, dacă este o decizie durabilă, într-un ADR.
- Se preferă un vertical slice funcțional în locul construirii tuturor layerelor în avans.

### 3.3 La finalul fiecărui pas

Agentul trebuie să:

1. ruleze verificările backend/frontend relevante;
2. raporteze fișierele modificate și rezultatele testelor;
3. actualizeze `docs/implementation-status.md` cu:
   - pasul finalizat;
   - ce funcționează;
   - comenzile/testele executate;
   - decizii și abateri;
   - probleme cunoscute;
   - următorul pas exact;
4. nu marcheze pasul finalizat dacă unul dintre criteriile de ieșire lipsește.

## 4. Gates de calitate

### Gate 1 - Fundație sănătoasă

- repository curat și structură stabilă;
- backend și frontend compilează;
- testele de bază și analiza statică trec;
- rularea locală este documentată;
- nu există artefacte IDE/build urmărite în Git.

### Gate 2 - Funcționalitate de bază locală

- identity local, Product Spaces, membership, runde și propuneri funcționează end-to-end;
- autorizarea per proiect și confidențialitatea sunt testate;
- fluxul este demonstrabil fără SignalR și fără Azure.

### Gate 3 - Extragere corectă și realtime

- două cereri Start concurente produc un singur rezultat;
- două sau mai multe browsere văd aceeași animație și același rezultat;
- refresh/reconnect nu schimbă rezultatul;
- pierderea SignalR este reparată prin REST/polling.

### Gate 4 - MVP local release candidate

- flux E2E complet;
- responsive și accesibilitate de bază;
- testele automate și verificările de securitate trec;
- README și runbook local sunt complete;
- nu există secrete sau propuneri în loguri.

### Gate 5 - Azure pilot

- infrastructura este reproductibilă;
- Entra, Managed Identity, Azure SQL și Azure SignalR sunt validate;
- staging, smoke tests și rollback sunt verificate.

## 5. Planul de implementare

## Pasul 0 - Fixarea deciziilor MVP

### Scop

Închiderea deciziilor care ar produce rework în schema SQL, autorizare sau UI.

### Activități

- Creează `docs/adr/0001-mvp-decisions.md`.
- Înregistrează următoarele valori implicite:
  - numai `SystemAdmin` creează Product Spaces;
  - managerul poate propune dacă este membru activ;
  - minimum două propuneri pentru Start;
  - propunerile necâștigătoare rămân ascunse permanent în UI;
  - literele rundei sunt `A-Z` în MVP;
  - durata implicită este 5 secunde, interval permis 1-15 secunde;
  - deadline-ul este opțional;
  - după `Z`, managerul alege explicit următoarea literă;
  - retenția propunerilor necâștigătoare rămâne o configurare/politică de confirmat înainte de producție.
- Notează explicit ce rămâne deschis pentru Azure/organizație.

### Criteriu de ieșire

- ADR-ul există și nu mai există o decizie funcțională blocantă pentru MVP-ul local.

### Nu include

- cod;
- resurse Azure;
- alegerea finală a SKU-urilor sau a regiunii.

## Pasul 1 - Igienizarea și stabilizarea repository-ului

### Scop

Transformarea starterelor existente într-un monorepo sigur pentru lucru incremental.

### Backend

- Păstrează proiectul existent .NET 10.
- Adaugă `global.json` pentru SDK-ul .NET 10, cu o politică de roll-forward controlată.
- Adaugă `.editorconfig`, `Directory.Build.props` și, dacă este util, central package management.
- Adaugă `.gitignore` root pentru `.vs`, `bin`, `obj`, `*.user`, coverage și secrete locale.
- Elimină sample-ul WeatherForecast.

### Frontend

- Păstrează proiectul Flutter existent.
- Elimină counter sample-ul și testul aferent.
- Păstrează numai platformele necesare MVP-ului dacă această decizie este aprobată; altfel nu șterge platforme încă.
- Verifică `.gitignore` pentru `.dart_tool`, build și fișiere IDE.

### Repository

- Adaugă README root cu structura și comenzile de bază.
- Nu introduce formatare masivă a fișierelor generate neatinse.

### Verificări

- `dotnet build`;
- `dotnet test` dacă există teste;
- `flutter analyze`;
- `flutter test`;
- `flutter build web`.

### Criteriu de ieșire

- starterele compilează curat și `git status` nu listează artefacte generate ce ar trebui ignorate.

## Pasul 2 - Fundația backend

### Scop

Crearea structurii backend fără business logic.

### Activități

- Creează/aranjează proiectele:
  - `FS.Wheel.Api`;
  - `FS.Wheel.Core`;
  - `FS.Wheel.Infrastructure`;
  - `FS.Wheel.UnitTests`;
  - `FS.Wheel.IntegrationTests`.
- Configurează dependency direction:
  - Api -> Core + Infrastructure;
  - Infrastructure -> Core;
  - Core -> fără ASP.NET/EF/Azure.
- Configurează Controllers, OpenAPI și JSON camelCase.
- Adaugă `ProblemDetails` comun cu `code` și `traceId`.
- Adaugă `/health/live`, `/health/ready` și `/api/v1/version`.
- Injectează `TimeProvider`.
- Configurează logging cu redaction și correlation ID.
- Adaugă test smoke pentru pornirea aplicației.

### Criteriu de ieșire

- API-ul pornește, endpointurile tehnice răspund, iar dependency direction este respectată.

### Nu include

- EF entities;
- autentificare;
- SignalR;
- Product Spaces.

## Pasul 3 - Fundația Flutter Web

### Scop

Crearea app shell-ului și a limitelor dintre UI, state și transport.

### Activități

- Creează structura `app`, `core`, `features`, `shared`.
- Configurează tema și Material 3.
- Configurează `go_router` și rutele placeholder.
- Configurează Riverpod și bootstrap-ul aplicației.
- Creează HTTP client-ul unic și parserul `ProblemDetails`.
- Creează modelele comune pentru loading/data/empty/error/forbidden/conflict/offline.
- Adaugă configurare pentru API base URL în Development și same-origin în producție.
- Creează pagini placeholder pentru Home, Project/Round, Manager, Members și History.
- Adaugă widget tests pentru app shell și routing.

### Criteriu de ieșire

- navigarea directă la fiecare rută funcționează în Flutter Web;
- UI-ul nu apelează direct HTTP;
- `flutter analyze`, test și web build trec.

### Nu include

- business UI;
- autentificare reală;
- roata.

## Pasul 4 - Runtime local și persistență

### Scop

Obținerea unei baze SQL Server reproductibile pentru dezvoltare și teste.

### Activități

- Adaugă SQL Server local prin Docker Compose sau o alternativă explicit aprobată.
- Configurează EF Core SQL Server în Infrastructure.
- Configurează retry pentru erori tranzitorii.
- Separă connection string-ul local de configurația versionată; fără parole reale în Git.
- Adaugă mecanismul de migrări și o comandă documentată de aplicare locală.
- Configurează integration tests cu SQL Server real/containerizat, nu providerul EF InMemory pentru regulile relaționale.
- Adaugă readiness check pentru baza de date.

### Criteriu de ieșire

- un dezvoltator poate porni SQL, aplica o migrare goală/baseline și rula integration tests din README.

## Pasul 5 - Spike realtime Flutter Web

### Scop

Eliminarea timpurie a celui mai mare risc tehnic, fără implementarea fluxului de business.

### Backend

- Adaugă un hub minimal de development.
- Adaugă un endpoint care publică un eveniment de test.
- Păstrează contractul separat de business events.

### Frontend

- Definește interfața `RoundRealtimeClient` înainte de alegerea pachetului.
- Testează un client Dart cu suport web real.
- Verifică negotiate, WebSocket, receive, reconnect și stop/dispose.
- Dacă soluția Dart nu trece, testează wrapper JS-interop peste clientul oficial Microsoft SignalR, inclus local în artifact.

### Verificări

- Chrome și Edge;
- două taburi;
- restart backend;
- refresh;
- pierderea temporară a conexiunii.

### Criteriu de ieșire

- ADR `0002-flutter-signalr-client.md` cu opțiunea aleasă, dovezi și fallback;
- adapterul are teste și nu este importat direct de feature-uri.

### Nu include

- grupuri de proiect/rundă;
- evenimente reale;
- Azure SignalR.

## Pasul 6 - Modelul de domeniu și schema inițială

### Scop

Implementarea invariantelor persistente înaintea endpointurilor de business.

### Activități

- Implementează entitățile:
  - User;
  - ProductSpace;
  - ProjectMembership;
  - ReleaseRound;
  - Submission;
  - DrawAudit;
  - AuditEvent;
  - IdempotencyRecord.
- Implementează enum-urile de rol, membership status și round status.
- Configurează explicit EF mappings, lungimi, Unicode, delete behavior și timestamps.
- Configurează `RowVersion` pe ProductSpace și ReleaseRound.
- Configurează constrângerile unice și filtered indexes.
- Garantează o singură rundă activă per proiect prin schemă.
- Creează migrarea inițială.
- Scrie teste de integrare pentru toate constrângerile importante.

### Criteriu de ieșire

- baza poate fi creată de la zero;
- indecșii și concurența sunt demonstrate prin teste;
- schema nu depinde de API DTO-uri.

## Pasul 7 - Identity vertical slice

### Scop

Identitate locală stabilă și contractul care va suporta ulterior Easy Auth.

### Backend

- Definește `ICurrentUser`/identity adapter în Core.
- Implementează auth handler de Development cu utilizatori configurați.
- Adaugă startup guard care interzice dev auth în alte medii.
- Implementează upsert User după `TenantId + EntraObjectId`.
- Asociază invitația pending prin e-mail normalizat la primul login.
- Implementează `GET /api/v1/me`.
- Adaugă test auth scheme pentru API tests.

### Frontend

- Implementează `SessionRepository` și `SessionController`.
- Bootstrap-ul încarcă `/me` înaintea rutelor protejate.
- Tratează loading, session expired, forbidden și logout placeholder.

### Teste obligatorii

- același Object ID cu e-mail schimbat păstrează același User;
- tenant greșit este respins;
- utilizator neautentificat primește 401;
- auth-ul de development nu poate fi activ în Production.

### Criteriu de ieșire

- aplicația locală identifică utilizatorul și Flutter afișează profilul primit de la API.

## Pasul 8 - Product Spaces vertical slice

### Scop

Primul feature complet, de la SQL până la UI.

### Backend

- Implementează create/list/get/rename/archive.
- Implementează slug și reguli de nume.
- Implementează resource authorization.
- Folosește ETag/If-Match pentru update.
- Returnează numai proiectele accesibile.
- Scrie AuditEvent pentru operațiile administrative.

### Frontend

- Implementează Home cu loading/empty/error/data.
- Implementează cardurile proiectelor și navigarea.
- Implementează creare/editare doar când capabilitățile permit.
- Tratează conflictul 409 prin refresh controlat.

### Teste obligatorii

- utilizatorul nu vede proiecte fără membership;
- managerul proiectului A nu modifică proiectul B;
- conflict ETag;
- widget tests pentru lista goală și eroare.

### Criteriu de ieșire

- un SystemAdmin creează un proiect, îl deleagă și utilizatorii văd exact proiectele permise.

## Pasul 9 - Memberships și invitații

### Scop

Administrarea listei reutilizabile de participanți.

### Backend

- Implementează list/add/change role/deactivate.
- Normalizează e-mailul invitației.
- Previne duplicate active/pending.
- Păstrează istoricul la dezactivare.
- Autorizează numai managerii proiectului/SystemAdmin.
- Nu permite unui manager să se auto-eleveze la SystemAdmin.
- Publică doar un contract intern placeholder pentru `MembershipChanged`.

### Frontend

- Implementează Members screen.
- Afișează membri asociați și invitații pending.
- Implementează formulare și confirmări pentru acțiuni distructive.
- Nu expune detalii despre alte proiecte.

### Teste obligatorii

- invitation claim la login;
- duplicate e-mail;
- dezactivare fără ștergerea istoricului;
- cross-project IDOR.

### Criteriu de ieșire

- managerul poate pregăti lista de participanți pentru rundele viitoare.

## Pasul 10 - Lifecycle-ul rundei

### Scop

Implementarea state machine fără propuneri și fără draw.

### Backend

- Implementează metode de domeniu pentru Draft/Open/Locked/Cancelled.
- Implementează create/update/open/lock/cancel/state.
- Adaugă sugestia literei următoare fără a o aplica implicit după `Z`.
- Verifică o singură rundă activă per proiect.
- Folosește RowVersion/ETag.
- Tranzițiile ilegale returnează `round.invalid_state` cu 409.

### Frontend

- Implementează Project/Round shell și Manager dashboard.
- Afișează prompt, literă, status și capabilități.
- Implementează create/configure/open/lock/cancel.
- Confirmă Lock și Cancel.

### Teste obligatorii

- matricea completă de tranziții valide/invalide;
- două încercări concurente de a crea o rundă activă;
- UI fără acțiuni nepermise, dar API rămâne autoritar.

### Criteriu de ieșire

- managerul poate duce local o rundă până la Locked/Cancelled.

## Pasul 11 - Propunerile

### Scop

Flux complet pentru propunerea proprie, cu confidențialitate verificată.

### Backend

- Implementează normalizarea în Core.
- Implementează validarea lungimii, caracterelor și literei.
- Implementează PUT/DELETE pentru propria propunere.
- Verifică membership și status în aceeași unitate tranzacțională.
- Implementează soft delete.
- Implementează participation summary fără textele propunerilor.
- Mapează erorile duplicate/invalid letter la coduri stabile.

### Frontend

- Implementează formularul submit/edit/delete.
- Replica validarea doar pentru feedback instant.
- Afișează read-only după lock și motivul.
- Managerul vede numerele și lista participanților, nu propunerile.

### Teste obligatorii

- o propunere activă per user/rundă;
- nume normalizat unic;
- două submit-uri concurente;
- edit/delete după lock respinse;
- test de contract că răspunsurile nu expun alte propuneri.

### Criteriu de ieșire - Gate 2

- fluxul identity -> project -> members -> round -> submissions funcționează local end-to-end.

## Pasul 12 - Extragerea corectă, fără realtime

### Scop

Corectitudinea rezultatului înaintea animației.

### Backend

- Definește `IRandomSelector` și implementarea criptografică.
- Implementează `DrawService` separat de controller.
- Folosește execution strategy + tranzacție.
- Acceptă Open/Locked și persistă direct Spinning.
- Ordonează stabil candidații.
- Persistă SelectedSubmissionId, timestamps, DrawAudit și IdempotencyRecord.
- Implementează minimum două propuneri.
- Implementează finalizarea idempotentă după `SpinEndsAtUtc`.
- Adaugă worker local și reconciliere defensivă în `GET state`.
- Nu expune winner înainte de Completed.

### Frontend

- Implementează Start și o stare textuală temporară de spinning.
- Calculează timpul rămas din timestamps server.
- După expirare, reîncarcă snapshot-ul.
- Nu implementează încă roata finală.

### Teste obligatorii

- zero/una/două propuneri;
- rol greșit și stare greșită;
- dublu-click cu aceeași Idempotency-Key;
- chei diferite concurente;
- conflict RowVersion;
- retry după răspuns pierdut;
- restart/recovery în Spinning;
- rezultat persistent după refresh.

### Criteriu de ieșire

- un singur câștigător este demonstrat la concurență, iar UI îl afișează numai după durata configurată.

## Pasul 13 - Contractul complet de stare și istoricul

### Scop

Stabilizarea contractului autoritar înainte de SignalR.

### Backend

- Definitivează `RoundStateResponse` și capabilitățile calculate.
- Include `stateVersion` monotonic.
- Implementează history paginat.
- Expune winningName numai pentru Completed.
- Verifică prin projection că SelectedSubmissionId și propunerile nu ies în DTO.
- Generează/validează OpenAPI.

### Frontend

- Definitivează modelele și repository-urile.
- Implementează `ProjectRoundController` bazat numai pe REST.
- Implementează History screen.
- Tratează state version și conflict refresh.

### Criteriu de ieșire

- aplicația completă funcționează prin REST/polling, fără dependență de SignalR.

## Pasul 14 - Realtime business integration

### Scop

Adăugarea notificărilor fără a schimba sursa de adevăr.

### Backend

- Implementează hub-ul autorizat.
- Validează membership înainte de join project/round groups.
- Implementează envelope cu `eventId`, `type`, `occurredAtUtc`, `roundId`, `stateVersion`.
- Publică RoundChanged, ParticipationChanged, SpinStarted, DrawCompleted și AccessRevoked.
- SpinStarted nu conține winner sau propuneri.
- Publică după commit; adaugă outbox dacă testele demonstrează fereastra de pierdere sau dacă se cere delivery robust pentru pilot.

### Frontend

- Conectează adapterul ales în `ProjectRoundController`.
- Ignoră evenimente vechi/duplicate.
- La gap, reconnect sau payload necunoscut face REST refresh.
- Implementează reconnect cu backoff.
- Implementează polling limitat ca fallback și îl oprește la reconectare.
- Oprește conexiunile la logout/dispose.

### Teste obligatorii

- două browsere/taburi;
- eveniment duplicat și out-of-order;
- client care intră târziu;
- reconnect în timpul Spinning;
- SignalR oprit complet;
- AccessRevoked.

### Criteriu de ieșire

- realtime accelerează UI-ul, iar eliminarea lui nu afectează corectitudinea rezultatului.

## Pasul 15 - Roata Flutter și accesibilitatea

### Scop

Finalizarea experienței vizuale fără a introduce logică de selecție în client.

### Activități

- Creează wheel widget determinist din `candidateCount` și `animationSeed`.
- Segmente anonime, fără nume înainte de Completed.
- Calculează progresul din StartedAtUtc/SpinEndsAtUtc.
- Suportă refresh în timpul animației.
- Implementează reduced motion.
- Afișează status și rezultat textual.
- Adaugă semantics/live announcement pentru câștigător.
- Verifică tastatura, focus, contrast, zoom 200% și dimensiuni responsive.
- Finalizează empty/loading/error/offline/conflict states pe toate ecranele.

### Teste obligatorii

- widget cu timp controlat;
- refresh la jumătatea animației;
- animație deja expirată;
- reduced motion;
- semantics pentru rezultat;
- desktop și viewport compact.

### Criteriu de ieșire - Gate 3

- minimum două browsere afișează aceeași durată și același rezultat, inclusiv după refresh/reconnect.

## Pasul 16 - Hardening local și E2E

### Scop

Transformarea fluxului demonstrabil într-un MVP local release candidate.

### Activități

- Adaugă rate limiting pe submit, membership și draw.
- Verifică security headers și CSP compatibil cu Flutter Web și SignalR.
- Verifică log redaction și telemetry locală.
- Adaugă teste IDOR pentru toate endpointurile cu resurse.
- Adaugă E2E cu manager + doi membri în contexte browser separate.
- Acoperă dublu Start, refresh, offline/reconnect, history și member removal.
- Verifică payloadurile de rețea pentru scurgeri de propuneri.
- Adaugă test minimal de încărcare pentru conectări și draw simultan.
- Curăță dead code, TODO-uri și warnings.

### Criteriu de ieșire

- toate testele unit/integration/widget/E2E trec repetabil;
- nu există problemă cunoscută care poate schimba rezultatul sau expune date.

## Pasul 17 - Documentație și Gate 4

### Scop

Închiderea MVP-ului local înainte de orice lucru Azure.

### Activități

- Actualizează README cu setup complet.
- Documentează utilizatorii auth locali și scenariul demo.
- Adaugă runbook pentru SQL, migrări, reset local și troubleshooting.
- Documentează contractele API/SignalR și codurile ProblemDetails.
- Rulează toate verificările dintr-un checkout curat.
- Produce checklist Gate 4 și consemnează rezultatul în status.

### Criteriu de ieșire - Gate 4

- un alt dezvoltator poate porni și demonstra MVP-ul numai din documentație;
- Azure poate începe fără datorii funcționale ascunse.

## Pasul 18 - Azure, Bicep și deployment - amânat până la final

### Precondiție

Gate 4 trecut și accesul la tenant/subscription confirmat.

### Ordine internă

1. ADR pentru regiune, SKU-uri, naming, tenant și medii;
2. Bicep pentru App Service, SQL, SignalR și monitoring;
3. Managed Identity și roluri minime;
4. Easy Auth/Entra single-tenant;
5. build Flutter în artifactul ASP.NET Core;
6. migrări ca pas separat;
7. staging slot;
8. smoke tests;
9. slot swap și rollback;
10. pilot cu un singur Product Space.

Acest pas nu se detaliază sau execută până la finalizarea MVP-ului local, exceptând clarificări care blochează o interfață locală.

## 6. Ordinea dependențelor

```text
0 Decizii
  -> 1 Repo
  -> 2 Backend foundation
  -> 3 Flutter foundation
  -> 4 SQL local
  -> 5 Realtime spike
  -> 6 Domain/schema
  -> 7 Identity
  -> 8 Projects
  -> 9 Memberships
  -> 10 Rounds
  -> 11 Submissions        [Gate 2]
  -> 12 Draw
  -> 13 State/history
  -> 14 Realtime
  -> 15 Wheel/a11y         [Gate 3]
  -> 16 Hardening/E2E
  -> 17 Documentation      [Gate 4]
  -> 18 Azure/deployment   [Gate 5]
```

Pașii nu se comasează implicit. Dacă doi pași sunt implementați împreună, ambele seturi de criterii și teste trebuie bifate separat în status.

## 7. Comenzile de verificare cumulative

Comenzile exacte pot fi ajustate după stabilizarea structurii, dar statusul trebuie să păstreze variantele curente.

Backend:

```powershell
dotnet restore API/FS.Wheel.slnx
dotnet format API/FS.Wheel.slnx --verify-no-changes
dotnet build API/FS.Wheel.slnx -c Release --no-restore
dotnet test --solution API/FS.Wheel.slnx --configuration Release --no-build
```

Frontend:

```powershell
Push-Location FE/wheel
dart format --output=none --set-exit-if-changed .
flutter analyze
flutter test
flutter build web --release
Pop-Location
```

E2E va avea o comandă separată după Pasul 16.

## 8. Definition of Done pentru fiecare pas

Un pas este `Completed` numai dacă:

- scopul și criteriul de ieșire sunt îndeplinite;
- testele relevante trec;
- nu sunt introduse regresii în verificările cumulative;
- regulile globale relevante au fost verificate;
- schimbările utilizatorului au fost păstrate;
- statusul a fost actualizat;
- problemele cunoscute și deciziile rămase sunt explicite;
- următorul pas este identificat fără ambiguitate.
