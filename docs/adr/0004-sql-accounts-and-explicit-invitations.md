# ADR 0004: Conturi SQL și acceptarea explicită a invitațiilor

- Status: Accepted
- Data: 2026-10-24
- Sursă: planul confirmat de utilizator pentru management complet din interfață.

Păstrăm Flutter Web, ASP.NET Core și SQL Server. Conturile configurate în fișiere sunt înlocuite cu conturi SQL și login email/parolă; folosim în continuare `PasswordHasher`, cookie-uri și antiforgery din ASP.NET Core.

Administratorul unic este creat o singură dată folosind configurația inițială și schimbă parola la primul login. Utilizatorii se înregistrează ca Member sau Manager, numai cu email `foundationsoft.com`, fără verificare prin email. Conturile sunt administrate în UI, inclusiv resetarea parolelor temporare și invalidarea sesiunilor.

Creatorul unui Product Space este persistent. Managerul vede doar spațiile proprii și poate participa la propriile runde. Administratorul are acces administrativ global. Member vede doar spațiile în care a acceptat invitația. Invitațiile rămân Pending până la Accept/Decline; loginul nu acordă acces automat. Nu se trimit emailuri.

Rolurile și statusurile vechi își păstrează valorile numerice. Conturile noi folosesc email unic și hash de parolă; identificatorii interni existenți sunt reutilizați, fără integrare cu Microsoft. Bazele de test AccountsV2 sunt separate, iar datele vechi nu sunt șterse.

Acest ADR înlocuiește partea de conturi configurate în fișiere din ADR 0003. Deploymentul Azure App Service și pipeline-ul Azure DevOps rămân la final.
