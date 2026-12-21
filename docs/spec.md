# Arjen ruoka-apuri — Päämäärittely (v1)

## 1. Yleiskuva ja lähtökohta

**Arjen ruoka-apuri** auttaa kiireistä kotikokkia keksimään nopeasti edullisia arkiruokia kaapista jo löytyvistä raaka-aineista, jotta suunnitteluun kuluu vähemmän aikaa ja ruokahävikki pysyy pienenä.

Tämä päämäärittely pohjautuu projektikuvaukseen [brief.md](./brief.md). Keskustelussa sovittiin, että erillistä klikattavaa prototyyppiä (`prototype/`) ei tehdä ennen päämäärittelyä, vaan siirrytään suoraan päämäärittelyyn ja tarkennetaan sitä tarvittaessa ominaisuuskohtaisten määrittelyjen yhteydessä.

---

## 2. Käyttäjäpolut (v1)

### Polku 1: Raaka-ainehaku ja reseptikortit
1. Käyttäjä syöttää käyttöliittymässä mielivaltaisen määrän kotona olevia raaka-aineita (1 tai useampia; `brief.md`:n perusesimerkkisyöte on 3 raaka-ainetta).
2. Jos syöte on tyhjä (ei yhtään annettua raaka-ainetta), sovellus ei tee hakua, vaan pyytää käyttäjää täydentämään vähintään yhden raaka-aineen.
3. Kun käyttäjä hakee, backend hakee paikallisesta reseptitietokannasta sopivat reseptit ja järjestää ne parhaiten osuvat ensin.
4. Tulokset näytetään kortteina. Jokaisessa kortissa näkyvät reseptin perustiedot (nimi, arvioitu valmistusaika, hintataso), osumatarkkuus (esim. `3/4` osumaa) sekä selkeästi puuttuvat raaka-aineet (ja tarvittaessa myös osuneet raaka-aineet).
5. Yhdellä raaka-aineella voi löytyä useita reseptejä; lisäämällä raaka-aineita käyttäjä voi tarkentaa tuloslistaa.
6. Jos mikään resepti ei osu annettuihin raaka-aineisiin, näytetään selkeä "ei osumia" -tila ohjeistuksella muokata tai karsia hakusanoja.

### Polku 2: Ateriaehdotuksen muokkaaminen
1. Käyttäjä valitsee haluamansa reseptikortin muokattavaksi ateriaehdotukseksi.
2. Käyttäjä voi muokata aterian nimeä, aineslistaa (lisätä, poistaa tai korvata aineksia), annosmäärää sekä omaa muistiinpanoa/valmistusohjetta.
3. Muokkaus koskee vain käyttäjän omaa luonnosta/tallennettavaa ateriaa eikä muuta tietokannan alkuperäistä reseptipohjaa.

### Polku 3: Tallennettujen aterioiden hallinta
1. Käyttäjä tallentaa muokatun aterian paikalliseen tietokantaan.
2. Käyttäjä näkee listan tallentamistaan aterioista, ja tiedot säilyvät sekä selaimen sivupäivityksen että backend-palvelimen uudelleenkäynnistyksen yli.
3. Käyttäjä voi avata tallennetun aterian tarkasteltavaksi, muokata sitä edelleen tai poistaa sen tietokannasta.

---

## 3. Vaiheiden rajat

### Kuuluu ensimmäiseen versioon (v1)
- Paikallinen reseptitietokanta, jossa on valmiina 12 suomenkielistä arkireseptiä (seed-data: 11 edullista ja 1 keskihintainen).
- Raaka-ainehaku mielivaltaisella määrällä raaka-aineita (1 tai useampia).
- Reseptitulosten näyttö kortteina: perustiedot, osumatarkkuus (esim. `3/4`) ja puuttuvat raaka-aineet.
- Valitun ateriaehdotuksen muokkaus (nimi, aineslista, annosmäärä, muistiinpano/ohje).
- Muokattujen aterioiden tallennus, tarkastelu, päivitys ja poisto paikallisessa tietokannassa (CRUD).
- Yhden käyttäjän paikallinen käyttö ilman kirjautumista ja ilman ulkoisia API-avaimia.

### Ei kuulu ensimmäiseen versioon (`brief.md`)
- Ostokset, ostoslistojen generointi tai kauppakohtainen hintahaku.
- Ravitsemusneuvonta (kalori- tai makroravinneanalyysit, terveysväittämät).
- Allergiaturvallisuuden lupaukset tai automaattinen allergeenisuodatus.

### Myöhemmät vaiheet (kurssin seuraavat moduulit ja jatkokehitys)
- **Moduuli 2 (AI-agentti):** Kielimalliin kytketty agentti backendin palvelukerroksen päälle ehdottamaan ja muokkaamaan aterioita keskustelun avulla.
- **Moduuli 3 (RAG):** Omasta aineistosta (esim. hävikki-, säilyvyys- ja budjettivinkkioppaista) lähdeviittein vastaava haku.
- **Käyttäjätilit ja kirjautuminen:** Esim. oma tunnistautuminen tai Azure Entra ID ja käyttäjäkohtainen tietojen eristys.
- **Pilvijulkaisu ja pilvitietokanta:** Tietokannan siirto Azure SQL Databaseen tai PostgreSQL:ään ja sovelluksen julkaisu Azureen.

---

## 4. Ominaisuudet ja hyväksymiskriteerit (linkkihakemisto)

Yksityiskohtaiset toimintasäännöt, UI-tilat, rajapinnat ja ominaisuuskohtaiset hyväksymiskriteerit löytyvät hakemistosta [features/README.md](./features/README.md):

| Tunniste | Ominaisuus / Kokonaisuus | Määrittely | AC-tunnisteet |
| --- | --- | --- | --- |
| **F1** | Raaka-ainehaku ja reseptikortit | [F1-ingredient-search/spec.md](./features/F1-ingredient-search/spec.md) | `AC-1`, `AC-2`, `AC-3` |
| **F2** | Ateriaehdotuksen muokkaaminen | [F2-meal-customization/spec.md](./features/F2-meal-customization/spec.md) | `AC-4` |
| **F3** | Tallennettujen aterioiden hallinta | [F3-saved-meals/spec.md](./features/F3-saved-meals/spec.md) | `AC-5`, `AC-6` |
| **Runko** | Sovellusrunko, paikallinen ajo ja yleiset v1-rajaukset | Tämä tiedosto (`docs/spec.md`) | `AC-7` |
| **F4 (Moduuli 2)** | Keskusteleva arkiruoka- ja korvausehdottaja (AI-agentti) | [F4-meal-assistant-agent/spec.md](./features/F4-meal-assistant-agent/spec.md) | `AC-8`, `AC-9`, `AC-10`, `AC-11` |
| **F5 (Moduuli 3)** | Kotikokin oppaiden RAG-haku ja lähdeviitteet | [F5-kitchen-guides-rag/spec.md](./features/F5-kitchen-guides-rag/spec.md) | `AC-12`, `AC-13`, `AC-14`, `AC-15` |

### Yleinen hyväksymiskriteeri (sovellusrunko ja rajaukset)

| Tunniste | Kuvaus | Tarkistusmenetelmä |
| --- | --- | --- |
| **AC-7** | Sovellus käynnistyy ja toimii paikallisesti ilman pilvi- tai LLM-avaimia, eikä käyttöliittymä anna ravitsemusneuvontaa tai allergiaturvallisuuden lupausta. | Paikallinen käynnistyssavutesti + käyttöliittymän katselmointi. |

### Agentti-yleiskuva (Moduuli 2 — toteutettu `0 €` offline-/valemallitasolla)

- **Tehtävä:** [F4-meal-assistant-agent/spec.md](./features/F4-meal-assistant-agent/spec.md) tulkitsee arkiruokakyselyn, etsii pohjareseptit tietokannasta ja ehdottaa sopivia aterioita.
- **Lukevat työkalut:** `search_recipes` (`SearchRecipesTool.cs` → `IRecipeSearchService`) ja `list_saved_meals` (`ListSavedMealsTool.cs` → `ISavedMealService`). Ei tietokantaan kirjoittavia työkaluja.
- **Toteutus (`backend/Agent/`):** `MealAssistantAgent`, `IAgentLlmClient` + `0 €` `OfflineAgentLlmClient`, `AgentSkillLoader` (`backend/Agent/Skills/pantry-meal-suggestion.md`) ja reitti `POST /api/agent/chat`.
- **Tietorajat:** Vain paikallisen SQLite-tietokannan `Recipes`- ja `SavedMeals`-taulut `Services/`-kerroksen kautta; ei pääsyä tiedostojärjestelmään tai komentoriville, eikä ostoslistoja, ravitsemusneuvontaa tai allergialupauksia.
- **Pysähtymisehdot:** Erilliset rajat per pyyntö — enintään `4` mallikierrosta, `6` työkalusuoritusta ja `20 s` kokonaisaika (`10` viimeisintä keskusteluvuoroa).
- **Suunnittelupäätökset:** Kirjattu tiedostoon [decisions.md](./decisions.md) (`ADR-001`–`ADR-007`).
- **Tila:** Silmukka, työkalut ja runtime-Skill on testattu xUnit-testeillä ja valemallilla (`FakeLlmClient`) + offline-integraatiotestillä; oikea ulkoinen malliajo on jätetty odottamaan (`0 €` -linjaus).

### RAG-yleiskuva (Moduuli 3 — toteutettu ja katselmoitu)

- **Toteutus (`backend/Rag/` + `frontend/`):** `MarkdownChunker` (`800/200`), `CorpusCatalogLoader`, `GeminiRagEmbedder` (`gemini-embedding-2-preview`, `768`), `SqliteVectorStore` (`backend/Data/rag-index/rag.db`), `RagRetrievalService`, `RagAnswerService` (`gemini-3.5-flash-lite`), `RagEvaluationService`, CLI (`rag chunks|index|search|ask|eval`), `POST /api/rag/ask`, agentin `search_docs`-työkalu ([SearchDocsTool.cs](../backend/Agent/Tools/SearchDocsTool.cs)) sekä React-osio *Kysy kotikokkioppaista* ([KitchenGuideSection.tsx](../frontend/src/components/KitchenGuideSection.tsx)).
- **Lähdeaineisto ja mittaustulos ([corpus.md](./corpus.md)):** 3 kuvitteellista suomenkielistä opasta (`12` katkelmaa), virallinen `rag eval` (`top_k=4`, `min_score=0.65`): **`hit@4 = 3/3`**, **`recall@4 = 4/4`**, vastaamattomien kieltäytyminen **`Q4`–`Q5 = 2/2`**.
- **Suunnittelupäätökset:** [decisions.md](./decisions.md) (`ADR-008`–`ADR-010`).
- **Avoimet tuotantosuojaukset (ei vielä toteutettu):** Ei kirjautumiseen sidottua käyttöoikeuseristystä HTTP-reitillä (paikallinen 2 hengen harjoitusaineisto), ei epäsuoran prompt-injektion testisarjaa eikä rate limitingiä/salaisuusholvia, eikä `POST /api/rag/ask` vielä näytä `last_index_status == "failed"` -varoitusta tai käytä koko ajon kattavaa monidokumenttitransaktiota. `MealAssistantAgent + search_docs` oikealla agentti-LLM:llä on edelleen testaamatta (`F4` on `0 €` offline-tilassa).

---

## 5. Keskeiset tiedot (tietomalli)

### `Recipe` (reseptipohja tietokannassa)
- `Id`: yksilöllinen tunniste
- `Title`: reseptin nimi (esim. *"Kermainen kanapasta"*)
- `Ingredients`: lista reseptin perusraaka-aineista `RecipeIngredient`-riveinä (`Name` ja `Amount`, esim. `"kanasuikaleet"`, `"300 g"`)
- `Instructions`: lyhyt valmistusohje
- `PrepMinutes`: arvioitu valmistusaika minuutteina
- `DefaultServings`: oletusannosmäärä
- `PriceTier`: arvioitu hintataso (`Edullinen` tai `Keskihintainen`)

### `RecipeMatchResult` (hakutuloskortin tietorakenne)
- `RecipeId`, `Title`, `PrepMinutes`, `DefaultServings`, `PriceTier`, `Instructions`: reseptin perustiedot litteänä DTO-rakenteena ([IRecipeSearchService.cs](../backend/Services/IRecipeSearchService.cs))
- `MatchedCount`: kuinka moni reseptin raaka-aineista löytyi käyttäjän syötteestä
- `TotalIngredientCount`: reseptin raaka-aineiden kokonaismäärä (näytetään muodossa `MatchedCount/TotalIngredientCount`, esim. `3/4`)
- `MatchedIngredients`: käyttäjän syötteeseen osuneet reseptin raaka-aineiden nimet tekstimuodossa
- `MissingIngredients`: reseptistä puuttuvat raaka-aineiden nimet tekstimuodossa *(ainesmäärien `Amount` tuonti korttiin ja muokkaimeen jätettiin myöhempään vaiheeseen)*

### `SavedMeal` (käyttäjän tallentama muokattu ateria)
- `Id`: yksilöllinen tunniste
- `SourceRecipeId`: valinnainen viite alkuperäiseen `Recipe`-tietueeseen (säilyttää yhteyden pohjareseptiin muuttamatta sitä)
- `Title`: käyttäjän muokkaama aterian nimi
- `Ingredients`: tallennetaan tietokantaan `IngredientsJson`-kenttänä ja välitetään API-DTO:ssa merkkijonolistana (`IReadOnlyList<string>`)
- `Servings`: käyttäjän valitsema annosmäärä (`1–20`)
- `Notes`: käyttäjän oma muistiinpano / valmistusohje
- `CreatedAt` / `UpdatedAt`: UTC-aikaleimat (`DateTimeKind.Utc`)

---

## 6. Tekninen rakenne (toteutettu v1)

- **`frontend/` — React + TypeScript + Vite**
  - Komponentti- ja yksikkötestit: **Vitest** (+ Testing Library).
  - Keskustelee backendin REST API:n kanssa paikallisesti (kehitysaikainen `/api`-proxy `http://localhost:5080`-osoitteeseen Vite-konfiguraatiossa).
- **`backend/` — ASP.NET Core Web API (.NET 10 LTS)**
  - **`Program.cs`:** Palvelurekisteröinti, `ContentRootPath`:iin sidottu SQLite-polun ratkaisu (`ResolveSqliteConnectionString`) ja yleinen poikkeuskäsittelijä (`UseExceptionHandler`, joka palauttaa siistit JSON-virheet ilman pinojälkiä).
  - **`Endpoints/`:** HTTP-reitit ja syötteiden perusvalidointi (`HealthEndpoints.cs`, `RecipeEndpoints.cs`, `SavedMealEndpoints.cs`).
  - **`Services/`:** HTTP-riippumaton palvelukerros (`IHealthService`, `IRecipeSearchService`, `ISavedMealService`). Tämä erottelu tekee saman logiikan kutsumisen helpoksi myös Moduulin 2 AI-agentille.
  - **`Models/`:** Tietomallit (`Recipe.cs`, `SavedMeal.cs`).
  - **`Data/`:** **Entity Framework Core + SQLite** (`AppDbContext.cs`, `DatabaseInitializer.cs`) sekä 12 reseptipohjan alustusdata (`RecipeSeedData.cs`).
- **`backend.Tests/` — xUnit-testiprojekti**
  - Palvelukerroksen yksikkötestit sekä SQLite-testitietokantaa käyttävät integraatiotestit.
- **Tuleva Azure-polku:**
  - Koska tietokantakerros toimii EF Coren päällä, paikallinen SQLite voidaan myöhemmin vaihtaa **Azure SQL Databaseen** tai **PostgreSQL:ään** vaihtamalla tietokantaprovider ja yhteysmerkkijono ilman sovelluslogiikan uudelleenkirjoittamista.

---

## 7. v1-toteutusratkaisut ja tietoiset rajaukset

- **Raaka-aineiden osumasääntö (v1):** Toteutettu kirjainkoosta riippumattomana `Contains`-osittaisosumana (esim. syöte `"kana"` osuu ainekseen `"kanasuikaleet"`). Tunnettu sivuilmiö on, että `"kana"` osuu myös sanoihin `"kananmuna"` ja `"porkkana"`. Suomen kielen taivutusmuodot (esim. `"perunaa"` vs. `"peruna"`) ja synonyymit jätettiin tietoisesti v1:n ulkopuolelle myöhempään vaiheeseen (tarkemmin [F1-ingredient-search/spec.md](./features/F1-ingredient-search/spec.md)).
- **Tasatilanteiden järjestys:** Jos kahdella reseptillä on sama määrä osumia, järjestys ratkaistaan pienimmän puuttuvien ainesten määrän, hinnan (`Edullinen` ensin), valmistusajan ja nimen perusteella.
- **Kortin esitystapa ja muokkaimen esitäyttö:** Hakutuloskortti korostaa puuttuvat raaka-aineet ja osumasuhteen (`MatchedCount/TotalIngredientCount`) sekä näyttää osuneet ainekset nimitasolla ([F1-ingredient-search/spec.md](./features/F1-ingredient-search/spec.md)). Ainesmäärien (`Amount`) tuonti korttiin ja muokkaimeen jätettiin myöhempään vaiheeseen.
- **Seed-reseptit:** Alkuperäisaineistoksi laadittiin 12 suomenkielistä arkireseptiä (11 edullista, 1 keskihintainen), ja kaikki kolme esimerkkisyötettä on testattu sekä automatisoidusti että selaimessa.

---

## 8. Tila ja seuraava vaihe

- **Tehty:** Projektiohjeet ([AGENTS.md](../AGENTS.md)), kolme Skilliä (`.agents/skills/`), ominaisuudet `F1`–`F3` on toteutettu testivetoisesti, katselmoitu (`review-and-audit`) ja korjattu v1-tasolle:
  - Agentin tarkistukset: xUnit `25/25`, Vitest `13/13`, `tsc -b && vite build` ja `dotnet build --no-restore` onnistuivat.
  - Käyttäjän vahvistukset: täydet backend-testit ajettu omassa terminaalissa läpi ja korjatun päivitysajan näkyminen vahvistettu selaimessa päivitetyissä korteissa.
  - Kaikki AC- ja katselmointitulokset sekä hyväksytyn v1:n rajat on kirjattu tiedostoon [learning-log.md](./learning-log.md) ja linkitetty hakemistoon [features/README.md](./features/README.md).
- **Seuraavaksi:** Kurssin **Moduuli 3 (`rag`)** on toteutettu ja katselmoitu (`AC-12`–`AC-15`, `85/85` xUnit, `17/17` Vitest, `tsc -b && vite build`, `rag eval`: `hit@4 = 3/3`, `recall@4 = 4/4`, `Q4`–`Q5 = 2/2`, käyttäjän selainkokeilu ok). Avoimet tuotanto- ja testipuutteet on kirjattu tiedostoon [decisions.md](./decisions.md) (`ADR-010`) ja siirretty `Evals`- ja `Harden`-moduulien pohjaksi. Seuraavana kurssissa on **Moduuli 4 (`brownfield`)**.
