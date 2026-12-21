# Ominaisuushakemisto (v1)

Tämä hakemisto kokoaa yhteen Arjen ruoka-apurin ensimmäisen version hyväksyttävät ominaisuusmäärittelyt ja projektin kaikki yksilölliset hyväksymiskriteerit (`AC`).

## Ominaisuudet

| Tunniste | Ominaisuus | Tila | Määrittely | AC-tunnisteet |
| --- | --- | --- | --- | --- |
| **F1** | Raaka-ainehaku ja reseptikortit | Toteutettu ja katselmoitu (v1) | [F1-ingredient-search/spec.md](./F1-ingredient-search/spec.md) | `AC-1`, `AC-2`, `AC-3` |
| **F2** | Ateriaehdotuksen muokkaaminen | Toteutettu ja katselmoitu (v1) | [F2-meal-customization/spec.md](./F2-meal-customization/spec.md) | `AC-4` |
| **F3** | Tallennettujen aterioiden hallinta | Toteutettu ja katselmoitu (v1) | [F3-saved-meals/spec.md](./F3-saved-meals/spec.md) | `AC-5`, `AC-6` |
| **Runko** | Sovellusrunko, paikallinen ajo ja yleiset rajaukset | Toteutettu ja katselmoitu (v1) | [../spec.md](../spec.md) | `AC-7` |
| **F4** | Keskusteleva arkiruoka- ja korvausehdottaja (AI-agentti, Moduuli 2) | Toteutettu (`0 €` offline/valemalli; oikea malliajo odottaa) | [F4-meal-assistant-agent/spec.md](./F4-meal-assistant-agent/spec.md) | `AC-8`, `AC-9`, `AC-10`, `AC-11` |
| **F5** | Kotikokin oppaiden RAG-haku ja lähdeviitteet (Moduuli 3) | Toteutettu ja katselmoitu (Moduuli 3) | [F5-kitchen-guides-rag/spec.md](./F5-kitchen-guides-rag/spec.md) | `AC-12`, `AC-13`, `AC-14`, `AC-15` |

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
| **AC-8** | `F4-meal-assistant-agent` | Lukeva työkalu `search_recipes` kuvaa skeemansa, validoi syötteen ja palauttaa aidot SQLite-tulokset, tyhjän tuloksen tai jäsennellyn virheen ilman mallia. | xUnit-yksikkö- ja integraatiotestit ilman mallia |
| **AC-9** | `F4-meal-assistant-agent` | Silmukka valvoo erillisiä rajoja (`≤ 4` mallikierrosta, `≤ 6` työkalusuoritusta, `≤ 20 s`) ja kirjaa `RunId`, `Mode`, `ToolsUsed` ja `StopReason` ilman salaisuuksia. | xUnit-testit valemallilla (`FakeLlmClient`) |
| **AC-10** | `F4-meal-assistant-agent` | `Recipes`- ja `SavedMeals`-taulut pysyvät muuttumattomina, `ReferencedRecipeIds` vastaavat vain työkalun palauttamia `RecipeId`-arvoja eikä vastaus sisällä kiellettyjä lupauksia. | xUnit-integraatiotesti SQLite-kannalla + katselmointi |
| **AC-11** | `F4-meal-assistant-agent` | Runtime-Skill (`backend/Agent/Skills/*.md`) latautuu järjestelmäkontekstiin ja sen vaikutus samoihin testitapauksiin on vertailtu eristetyllä datalla. | xUnit-testi Skill-lataajalle + vertailu `learning-log.md`:ssä |
| **AC-12** | `F5-kitchen-guides-rag` | Pilkkominen, indeksointi ja `top-k`-haku palauttavat lähteen, otsikkopolun, tunnisteen, pisteen ja tekstin valittavalla indeksihakemistolla. | xUnit-testit + hakukoe `Q1`–`Q5` |
| **AC-13** | `F5-kitchen-guides-rag` | Vastaus/liitäntä käyttää numeroituja viitteitä (`[1]`), validoi tunnisteet ja käsittelee tyhjän sekä riittämättömän haun keksimättä vastausta. | xUnit-testit + väitteiden tarkistus lähteestä |
| **AC-14** | `F5-kitchen-guides-rag` | Vastattaville kysymyksille (`Q1`–`Q3`) on mitattu `hit@k` ja vastaamattomat (`Q4`–`Q5`) arvioitu erikseen `docs/corpus.md`:ssä. | Arviointiajo + `docs/corpus.md` |
| **AC-15** | `F5-kitchen-guides-rag` | Testi-indeksissä muuttunut dokumentti päivittyy, poistettu ei palaudu ja epäonnistunut indeksointi näkyy virheenä; lukuoikeus kirjattu. | xUnit-elinkaaritestit + katselmointi |
