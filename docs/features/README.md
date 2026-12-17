# Ominaisuushakemisto (v1)

Tämä hakemisto kokoaa yhteen Arjen ruoka-apurin ensimmäisen version hyväksyttävät ominaisuusmäärittelyt ja projektin kaikki yksilölliset hyväksymiskriteerit (`AC`).

## Ominaisuudet

| Tunniste | Ominaisuus | Tila | Määrittely | AC-tunnisteet |
| --- | --- | --- | --- | --- |
| **F1** | Raaka-ainehaku ja reseptikortit | Toteutettu — odottaa katselmointia | [F1-ingredient-search/spec.md](./F1-ingredient-search/spec.md) | `AC-1`, `AC-2`, `AC-3` |
| **F2** | Ateriaehdotuksen muokkaaminen | Toteutettu — odottaa katselmointia | [F2-meal-customization/spec.md](./F2-meal-customization/spec.md) | `AC-4` |
| **F3** | Tallennettujen aterioiden hallinta | Toteutettu — odottaa katselmointia | [F3-saved-meals/spec.md](./F3-saved-meals/spec.md) | `AC-5`, `AC-6` |
| **Runko** | Sovellusrunko, paikallinen ajo ja yleiset rajaukset | Toteutettu — odottaa katselmointia | [../spec.md](../spec.md) | `AC-7` |

---

## Projektin AC-tunnisteet (yksilöllinen luettelo)

| Tunniste | Ominaisuus | Tiivistelmä | Tarkistusmenetelmä |
| --- | --- | --- | --- |
| **AC-1** | `F1-ingredient-search` | Mielivaltainen määrä raaka-aineita (1+), parhaiten osuvat ensin; kolme esimerkkisyötettä ja tarkennus lisäaineksilla toimivat. | xUnit + selainkokeilu |
| **AC-2** | `F1-ingredient-search` | Hakutuloskortissa näkyy osumatarkkuus (`MatchedCount/TotalIngredientCount`, esim. `3/4`) ja luettelo puuttuvista raaka-aineista. | xUnit + Vitest / selainkokeilu |
| **AC-3** | `F1-ingredient-search` | Tyhjä syöte pyytää täydentämään ilman hakukutsua; osumaton haku näyttää selkeän tyhjän tilan. | xUnit + Vitest / selainkokeilu |
| **AC-4** | `F2-meal-customization` | Käyttäjä voi muokata aterian nimeä, aineslistaa, annosmäärää ja muistiinpanoa/ohjetta muuttamatta alkuperäistä reseptipohjaa. | xUnit + selainkokeilu |
| **AC-5** | `F3-saved-meals` | Tallennettu muokattu ateria säilyy SQLite-tietokannassa sivun päivityksen ja palvelimen uudelleenkäynnistyksen yli. | xUnit-integraatiotesti + selainkokeilu |
| **AC-6** | `F3-saved-meals` | Tallennettua ateriaa voi muokata ja sen voi poistaa tietokannasta niin, että muutos säilyy päivityksen yli. | xUnit-integraatiotesti + selainkokeilu |
| **AC-7** | Sovellusrunko / v1 | Sovellus käynnistyy paikallisesti ilman pilvi- tai LLM-avaimia, eikä UI sisällä ravitsemusneuvontaa tai allergiaturvallisuuslupauksia. | Paikallinen savutesti + UI-katselmointi |
