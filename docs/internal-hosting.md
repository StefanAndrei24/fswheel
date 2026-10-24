# Găzduire internă — deployment amânat

Ținta confirmată este Azure App Service, cu Azure DevOps pentru build/deployment. Publicarea se face numai în etapa finală.

Aplicația rămâne un singur host ASP.NET Core care servește Flutter Web și API-ul, cu SQL Server. Loginul folosește email și parolă, iar conturile, rolurile și parolele hash-uite sunt în SQL. Nu se configurează conturi individuale în fișiere și nu se mai folosește `--add-user`.

Pentru testarea locală și fluxurile de conturi, urmează `docs/accounts-and-access.md` și `scripts/Start-AccountsTest.ps1`. Acestea folosesc o bază nouă, separată de bazele precedente.

La instalarea finală, migrările se aplică înainte de pornire și se configurează `ConnectionStrings__Wheel`, `BootstrapAdmin__Email` și `BootstrapAdmin__Password`. Administratorul se creează numai dacă nu există deja și este obligat să schimbe parola inițială. Configurația nu resetează parolele conturilor existente.

Frontendul și API-ul sunt servite din aceeași origine HTTPS. Resursele Flutter sunt incluse local în pachet. `/health/live` și `/health/ready` verifică procesul și conexiunea SQL. Nu este necesară integrarea Microsoft/AD/B2C pentru autentificare.

Pachetul vechi `artifacts/FsWheel-internal.zip` aparține versiunii anterioare cu conturi în fișier; nu se folosește pentru noul flux AccountsV2. Pachetul final de deployment se reconstruiește după acceptarea testării.
