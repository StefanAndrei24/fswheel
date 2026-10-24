# Conturi și acces

## Pornire pentru testare

Din rădăcina repository-ului:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Start-AccountsTest.ps1
```

Scriptul cere parola inițială fără să o afișeze, construiește aplicația și pornește `https://localhost:7464`. Folosește exclusiv baza LocalDB `FSWheel_AccountsV2`, separată de bazele anterioare. Necesită .NET SDK 10, Flutter și certificatul HTTPS de dezvoltare deja configurat pe stație. Oprește instanța de test existentă înainte de a porni alta pe același port.

Administratorul inițial are implicit emailul `admin@foundationsoft.com`; parametrul `-AdminEmail` îl poate schimba la prima instalare. Nu există o parolă implicită în cod. Configurația echivalentă este `BootstrapAdmin:Email` și `BootstrapAdmin:Password`, respectiv variabilele `BootstrapAdmin__Email` și `BootstrapAdmin__Password`.

Migrările se aplică înainte de pornire. La prima pornire se creează administratorul SQL. La pornirile ulterioare nu se resetează parola și nu se creează alt administrator, chiar dacă valorile inițiale din configurație se schimbă. Primul login impune o parolă nouă, diferită de cea temporară.

## Utilizare

1. **Administrator:** se autentifică folosind emailul și parola inițială, schimbă parola, apoi se autentifică din nou. Din Home → Accounts poate lista conturile, schimba roluri, activa/dezactiva și reseta parole. Vede și administrează toate Product Spaces.
2. **Înregistrare:** Create account → nume complet, email, parolă și confirmare, Member sau Manager. Domeniul permis este exact `foundationsoft.com`. Nu se trimit mesaje de verificare și nu se solicită Microsoft/AD/B2C.
3. **Manager:** creează Product Spaces proprii și runde; poate introduce propria propunere. Vede exclusiv spațiile create de el. Din Manage → Members invită participanți folosind numai emailul lor.
4. **Member:** pe Home vede numele managerului și spațiului pentru fiecare invitație, cu Accept/Decline. Acceptarea acordă acces la rundă și istoric. Refuzul nu acordă acces. Într-o rundă Open își poate crea, edita sau retrage doar propria propunere.
5. **Invitații:** funcționează și înainte de înregistrare, dar rămân Pending până la acceptare. Loginul nu acceptă invitațiile. Managerul poate folosi Refresh pe Members pentru stările actuale și Invite again după Declined. Nu se trimit emailuri.
6. **Parole:** fiecare utilizator are Change password pe Home. Pentru o parolă uitată, administratorul setează o parolă temporară din Accounts și o comunică separat; următorul login impune schimbarea ei.

Administratorul unic nu poate fi dezactivat sau retrogradat. Utilizatorii nu își schimbă singuri rolul după înregistrare. Promovarea Member → Manager revocă participarea și invitațiile din alte spații. Retrogradarea Manager → Member necesită arhivarea tuturor spațiilor sale ne-arhivate. Dezactivarea și schimbările de parolă/rol invalidează sesiunile existente; istoricul și rezultatele rămân păstrate.

Un Manager nu poate primi acces ca participant în spațiul altui Manager. Invitarea unui Manager existent este respinsă; înregistrarea ca Manager anulează invitațiile Pending primite anterior.

## Contracte

- `GET /api/v1/auth/csrf` și headerul `X-CSRF-TOKEN` pentru modificări.
- `POST /api/v1/auth/register`: `displayName`, `email`, `password`, `role` (`Member`/`Manager`).
- `POST /api/v1/auth/login`: `email`, `password`; `POST /api/v1/auth/logout` închide sesiunea.
- `GET /api/v1/me` include `systemRole` și `mustChangePassword`.
- `POST /api/v1/auth/change-password`: `currentPassword`, `newPassword`; închide sesiunile existente și solicită login nou.
- `GET /api/v1/admin/users`, `PATCH /api/v1/admin/users/{id}` cu `role`/`isActive`, `POST /api/v1/admin/users/{id}/reset-password` cu `temporaryPassword`.
- `GET /api/v1/me/invitations`; `POST /api/v1/me/invitations/{id}/accept` sau `/decline`.
- `POST /api/v1/projects/{id}/members`: doar `email`; rolul participantului este Member. Schimbarea rolurilor de cont se face exclusiv prin API-ul de administrator.

Emailurile duplicate sunt respinse indiferent de majuscule. Operațiile pe invitațiile altcuiva întorc 404. Răspunsurile incompatibile/concurente întorc 409. Până la schimbarea parolei temporare, operațiile de business întorc 403 `account.password_change_required`.

## Verificări

```powershell
dotnet build API/FS.Wheel.slnx -c Release
dotnet test --solution API/FS.Wheel.slnx --configuration Release --no-build
```

Testele de integrare folosesc implicit `FSWheel_AccountsV2_IntegrationTests`. Pentru un SQL separat se configurează `FSWHEEL_ACCOUNTS_TEST_SQL_CONNECTION_STRING`. Baza trebuie dedicată testelor. Conturile de development și testele istorice fără parolă sunt adaptoare explicite, nu conturi de login utilizabile în Production.

Testarea manuală completă folosește un administrator, doi manageri și doi membri, în sesiuni separate sau cu logout între conturi: bootstrap → schimbare parolă → sign up → izolare manageri → invitație → Accept/Decline → propuneri → extragere → refresh/istoric → resetare/dezactivare.

Publicarea Azure App Service și pipeline-ul Azure DevOps rămân pentru etapa de deployment.
