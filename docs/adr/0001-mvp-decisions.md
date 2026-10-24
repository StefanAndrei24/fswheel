# ADR 0001 - Deciziile funcționale pentru MVP

- Status: Accepted
- Data: 2026-08-30
- Domeniu: MVP local și contractele aplicației

## Context

Release Name Wheel trebuie implementat incremental, fără ca deciziile funcționale deschise să producă modificări repetate în schema SQL, autorizare, API sau Flutter. Acest ADR fixează valorile implicite folosite pentru MVP-ul local. Deciziile de infrastructură Azure rămân în afara acestui ADR.

## Decizii

### Crearea Product Spaces

Numai un utilizator cu rol global `SystemAdmin` poate crea un Product Space. După creare, acesta poate delega unul sau mai mulți manageri prin membership-ul proiectului.

### Participarea managerului

Un manager poate trimite o propunere dacă are membership activ în proiect. Rolul de manager nu implică automat participarea; membership-ul activ rămâne obligatoriu.

### Pragul minim pentru extragere

Start necesită minimum două propuneri active și eligibile. Pragul este constant pentru MVP și nu este configurabil per proiect.

### Confidențialitatea propunerilor

Propunerile necâștigătoare rămân ascunse permanent în UI și în API-urile de produs. Înainte de finalizare nu este expus nici câștigătorul. Accesul tehnic la datele persistente este limitat la suport/audit conform politicii organizației.

### Litera rundei

Pentru MVP, litera obligatorie este exact una dintre valorile ASCII `A-Z`. Numele propus poate conține litere Unicode, cifre, spațiu, cratimă și apostrof, dar primul caracter semnificativ trebuie să corespundă literei rundei, case-insensitive.

### Durata animației

Durata implicită este 5 secunde. Managerul poate configura o valoare între 1 și 15 secunde înainte de deschiderea rundei.

### Deadline

Deadline-ul este opțional în MVP. Blocarea manuală rămâne disponibilă indiferent dacă există un deadline. Automatizarea expirării poate fi implementată după fluxul manual corect.

### Comportamentul după Z

Nu se avansează automat de la `Z`. Managerul alege explicit următoarea literă sau începe un ciclu nou de la `A`.

### Retenția

Istoricul rundelor și câștigătorii sunt păstrați. Perioada de retenție pentru propunerile necâștigătoare trebuie confirmată înainte de producție; implementarea trebuie să permită aplicarea ulterioară a unei politici fără a schimba contractele publice.

## Consecințe

- Este necesar un rol global `SystemAdmin`, separat de rolurile per proiect.
- Manager dashboard și member experience pot fi disponibile aceluiași utilizator.
- API-ul și schema SQL trebuie să impună pragul minim, unicitatea și confidențialitatea.
- `RequiredLetter` poate fi modelat simplu și validat strict pentru `A-Z`.
- DTO-urile publice nu trebuie generate direct din entitățile EF.
- Politica de retenție rămâne o cerință operațională deschisă, nu un blocaj pentru MVP-ul local.

## Decizii amânate până la Azure/pilot

- tenantul și subscription-ul Azure;
- regiunea și SKU-urile;
- maparea `SystemAdmin` la Entra group sau app role;
- politica finală de retenție și cine poate consulta auditul tehnic;
- numărul de instanțe App Service și mecanismul de revocare SignalR la scale-out;
- private endpoints, Key Vault și cerințele organizaționale suplimentare.

Aceste puncte nu schimbă fluxul funcțional local și nu blochează implementarea până la Gate 4.

