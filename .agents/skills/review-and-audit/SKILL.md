---
name: review-and-audit
description: >-
  Use this skill when reviewing an implemented feature or the full application against
  docs/features/<id>/spec.md and docs/spec.md. Verifies AC criteria with real evidence,
  checks architecture, security, data handling, and UI/UX, and reports unchecked gaps honestly.
---

# Review and Audit

Ohjaa ominaisuuskohtaista katselmointia ja koko sovelluksen laadunvarmistusta.

## Katselmointiperiaatteet

1. **Ominaisuus kerrallaan:** Katselmoi jokainen toteutettu ominaisuus erikseen sen omaa `docs/features/<id>/spec.md`-tiedostoa vasten ja lisäksi ominaisuuksien yhteistoiminta `docs/spec.md`:n käyttäjäpolkujen mukaisesti.
2. **Näyttöön perustuva AC-raportointi:**
   - Raportoi jokaisesta AC-tunnisteesta: toteutuskohta (tiedosto/symboli), todellinen tarkistushavainto (testiajo tai selainkokeilu) ja tila: `läpäisty`, `hylätty`, `tarkistamatta` tai `rajauksen ulkopuolella`.
   - Älä väitä 100 prosentin kattavuutta äläkä merkitse kriteeriä läpäistyksi pelkän koodin lukemisen perusteella, jos testiajo tai selainkokeilu puuttuu.
3. **Laatu- ja riskitarkistukset (valitse soveltuvat ja perustele soveltumattomat):**
   - **Arkkitehtuuri:** Ovatko `Endpoints/`, HTTP-riippumaton `Services/`-kerros ja `Data/` selkeästi erillään? Onko v1-rajaukset pidetty?
   - **Tietoturva:** Validoidaanko syötteet palvelimella? Paljastaako virhevastaus sisäisiä pinojälkiä? Onko mukana kovakoodattuja salaisuuksia tai henkilötietoja? (Huom. kirjautuminen ja käyttöoikeuseristys ovat v1:n ulkopuolella — merkitse avoimeksi jatkovaihetta varten.)
   - **Tietojenkäsittely:** Säilyvätkö tallennetut tiedot sivun päivityksen ja palvelimen uudelleenkäynnistyksen yli? Muuttuuko alkuperäinen reseptipohja vahingossa? Käsitelläänkö puuttuvat ID:t (`404`) ja tyhjät tilat siististi?
   - **UI/UX:** Näkyvätkö puuttuvat raaka-aineet ja osumatarkkuus selkeästi kortissa? Toimiiko käyttöliittymä kapeallakin ruudulla (mobiilileveys)? Esiintyykö UI:ssa kiellettyä ravitsemusneuvontaa tai allergialupausta?
4. **Raportoi myös puutteet ja tarkistamattomat kohdat:**
   - Käytä pohjaa [review-checklist.md](./resources/review-checklist.md).
   - Erota agentin ajamat testit käyttäjän omista selainhavainnoista.
   - Kirjaa löydökset, korjaukset ja avoimet asiat tiedostoon `docs/learning-log.md`.
