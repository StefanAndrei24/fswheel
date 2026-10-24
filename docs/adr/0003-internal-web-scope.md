# ADR 0003: Finalizare pentru găzduire web internă

- Status: Accepted
- Data: 2026-10-24
- Sursă: decizia explicită a utilizatorului de a termina aplicația fără extinderea arhitecturii, pentru găzduire internă cu login simplu.

## Decizie

Păstrăm Flutter Web, API-ul ASP.NET Core, SQL Server și regulile de acces existente. Backendul servește și fișierele frontendului, din același pachet și aceeași origine.

Autentificarea folosește conturi individuale configurate de administrator, parole hash-uite cu `PasswordHasher` din ASP.NET Core și sesiuni cookie. Conturile reutilizează identitatea persistentă existentă, cu ID stabil. Nu adăugăm un model nou de identitate sau un serviciu separat. Logoutul închide sesiunea reală; cererile de modificare folosesc protecția antiforgery din framework.

Ecranele rundei verifică starea prin REST la fiecare trei secunde. Roata este o prezentare locală a extragerii serverului; rezultatul se afișează numai după finalizare. Workerul de finalizare rulează și în Production.

Ținta de închidere este fluxul login → proiect/participanți → rundă → propuneri → extragere → rezultat persistent/istoric → runda următoare, plus un pachet publicabil și instrucțiuni de instalare.

## Impact asupra planului anterior

Pașii 14–18 din planul inițial sunt înlocuiți de această țintă. Integrarea SignalR business, sincronizarea exactă a animației, Entra și infrastructura Azure/Bicep nu mai sunt cerințe de finalizare. Spike-ul realtime existent rămâne doar instrument de development, cu ruta Flutter exclusă din buildul Release.

Publicarea efectivă necesită serverul intern, SQL și un binding HTTPS configurat. Ghidul operațional este `docs/internal-hosting.md`.
