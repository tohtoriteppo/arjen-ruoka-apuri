# Oppimis- ja tarkistusloki — Arjen ruoka-apuri

## 2026-12-17 — v1-ominaisuuksien `F1`–`F3` TDD-toteutus (`greenfield / test-first`)

### 1. Yhteenveto TDD-sykleistä (RED → GREEN)

1. **`F1` — Raaka-ainehaku (`AC-1`, `AC-2`, `AC-3`):**
   - **RED 1 (palvelukerros):** [RecipeSearchServiceTests.cs](../backend.Tests/RecipeSearchServiceTests.cs) (`SearchByIngredients_WithThreeExampleIngredients_RanksBestMatchesFirstAndExcludesNonMatches`) epäonnistui odotetusti (`Expected: 2, Actual: 0`) tynkätoteutuksella.
   - **GREEN 1:** Toteutettiin [RecipeSearchService.cs](../backend/Services/RecipeSearchService.cs) (`Trim`, tyhjien/duplikaattien poisto, `Contains` kirjainkoosta riippumatta, järjestys osumien/puuttuvien/hintatason/ajan mukaan) → `3/3` läpäisty.
   - **RED 2 (loput F1-säännöt + API):** Laajennettiin `RecipeSearchServiceTests.cs` ja luotiin [RecipesApiTests.cs](../backend.Tests/RecipesApiTests.cs) → `8 passed, 3 failed` (API palautti `404 NotFound`).
   - **GREEN 2:** Luotiin 12 arkireseptin alustusdata ([RecipeSeedData.cs](../backend/Data/RecipeSeedData.cs)), [DatabaseInitializer.cs](../backend/Data/DatabaseInitializer.cs) ja `POST /api/recipes/search` ([RecipeEndpoints.cs](../backend/Endpoints/RecipeEndpoints.cs)) → `11/11` läpäisty.
2. **`F2` & `F3` — Aterian muokkaus ja pysyvä tallennus (`AC-4`, `AC-5`, `AC-6`):**
   - **RED:** Lisättiin [SavedMeal.cs](../backend/Models/SavedMeal.cs), [ISavedMealService.cs](../backend/Services/ISavedMealService.cs), tynkä `SavedMealService`, [SavedMealEndpoints.cs](../backend/Endpoints/SavedMealEndpoints.cs) sekä testit [SavedMealServiceTests.cs](../backend.Tests/SavedMealServiceTests.cs) ja [SavedMealsApiTests.cs](../backend.Tests/SavedMealsApiTests.cs) → `11 passed, 10 failed`.
   - **GREEN:** Toteutettiin [SavedMealService.cs](../backend/Services/SavedMealService.cs) (validointi, JSON-aineslista, `SourceRecipeId`-viitteen tarkistus ilman pohjareseptin muuttamista, SQLite-CRUD ja `UpdatedAt`-järjestys) → `21/21` läpäisty.
3. **Frontend (`F1`–`F3`, React + Vitest):**
   - **RED:** Kirjoitettiin [recipesApi.test.ts](../frontend/src/api/recipesApi.test.ts), [RecipeSearchSection.test.tsx](../frontend/src/components/RecipeSearchSection.test.tsx) ja laajennettiin [App.test.tsx](../frontend/src/App.test.tsx) tynkien päälle → `2 passed, 6 failed`.
   - **GREEN:** Toteutettiin [recipesApi.ts](../frontend/src/api/recipesApi.ts), [mealsApi.ts](../frontend/src/api/mealsApi.ts), [RecipeSearchSection.tsx](../frontend/src/components/RecipeSearchSection.tsx), [MealEditor.tsx](../frontend/src/components/MealEditor.tsx), [SavedMealsSection.tsx](../frontend/src/components/SavedMealsSection.tsx) ja [App.tsx](../frontend/src/App.tsx) → `8/8` läpäisty ja `npm run build` onnistui.

---

### 2. Ajetut tarkistukset lopullisen muutoksen jälkeen

| Tarkistus | Komento | Tulos |
| --- | --- | --- |
| Backend-build | `dotnet build backend/ArjenRuokaApuri.Api.csproj --no-restore` | Onnistui (0 virhettä, 0 varoitusta) |
| Backend-testit (xUnit) | `dotnet test backend.Tests/ArjenRuokaApuri.Tests.csproj --no-restore` | **21/21 läpäisty** |
| Frontend-testit (Vitest) | `npm test` (kansiossa `frontend/`) | **8/8 läpäisty** (3 testitiedostoa) |
| Frontend-build (`tsc -b && vite build`) | `npm run build` (kansiossa `frontend/`) | Onnistui |
| Live-API-savutesti (kansiossa juuri) | `dotnet run --project backend/ArjenRuokaApuri.Api.csproj --no-build --urls http://localhost:5080` + `GET /api/health`, `POST /api/recipes/search`, `GET /api/meals` | `200 OK` kaikille; seed-haku `["kana","pasta","kerma"]` palautti kärjessä *"Kermainen kanapasta"* (`3/4`, puuttuva `"sipuli"`), `GET /api/meals` palautti `[]` |

---

### 3. AC-tunnisteiden kytkentä testeihin

| AC | Kuvaus | Automatisoidut testit | Muu tarvittava tarkistus |
| --- | --- | --- | --- |
| **AC-1** | Mielivaltainen määrä aineksia, järjestys, tarkennus | `RecipeSearchServiceTests` (kolme esimerkkiainesta, yksittäinen + tarkennus, tasatilanteet); `RecipesApiTests.PostSearch_WithThreeExampleIngredients_ReturnsSeededMatchesTopFirst`; `recipesApi.test.ts` | Selainkokeilu oikealla seed-kannalla |
| **AC-2** | Osumatarkkuus (`3/4`) ja puuttuvat ainekset kortissa | `RecipeSearchServiceTests.SearchByIngredients_MultiWordAndFullMatch_ReturnsZeroMissingIngredients`; `RecipeSearchSection.test.tsx` (`AC-2`) | Selainkokeilu |
| **AC-3** | Tyhjä syöte pyytää täydentämään; osumaton haku | `RecipeSearchServiceTests` (tyhjä syöte & 0 osumaa); `RecipesApiTests` (`400 BadRequest` & tyhjä `results`); `RecipeSearchSection.test.tsx` (`AC-3`) | Selainkokeilu |
| **AC-4** | Aterian muokkaus muuttamatta alkuperäistä reseptipohjaa | `SavedMealServiceTests.CreateAsync_CustomizedFromRecipe_SavesChangesWithoutModifyingOriginalRecipe`; `App.test.tsx` (`AC-4 & AC-5`) | Selainkokeilu |
| **AC-5** | Tallennetun aterian pysyvyys SQLite-kannassa | `SavedMealServiceTests` (uusi `DbContext`-instanssi); `SavedMealsApiTests.SavedMealsLifecycle_PersistsAcrossFactoryRestart_AndSupportsUpdateAndDelete`; `App.test.tsx` (`AC-4 & AC-5`) | Selainpäivitys + backendin oikea uudelleenkäynnistys |
| **AC-6** | Tallennetun aterian päivitys ja poisto | `SavedMealServiceTests.UpdateAndDeleteAsync_PersistsChangesAcrossDbContexts`; `SavedMealsApiTests`; `App.test.tsx` (`AC-6`) | Selainkokeilu |
| **AC-7** | Paikallinen ajo ilman pilvi-/LLM-avaimia, ei kiellettyjä lupauksia | `HealthSmokeTests`; `App.test.tsx` (kieltosanatarkistus) | Koko UI:n ja mobiilileveyden katselmointi |

---

### 4. Yksi toimiva käyttäjäpolku koodissa (Raaka-ainehaku `F1`)

1. Käyttäjä kirjoittaa hakukenttään `kana, pasta, kerma` komponentissa [RecipeSearchSection.tsx](../frontend/src/components/RecipeSearchSection.tsx) ja painaa *Hae reseptejä*.
2. `parseIngredientsInput` ja `searchRecipes` tiedostossa [recipesApi.ts](../frontend/src/api/recipesApi.ts) pilkkovat syötteen listaksi `["kana", "pasta", "kerma"]` ja lähettävät `POST /api/recipes/search`.
3. Kehitystilassa [vite.config.ts](../frontend/vite.config.ts) ohjaa `/api`-pyynnön osoitteeseen `http://localhost:5080`.
4. [RecipeEndpoints.cs](../backend/Endpoints/RecipeEndpoints.cs) vastaanottaa pyynnön ja kutsuu HTTP-riippumatonta palvelua [RecipeSearchService.cs](../backend/Services/RecipeSearchService.cs) (`SearchByIngredientsAsync`).
5. Palvelu lukee reseptit ja raaka-aineet EF Corella ([AppDbContext.cs](../backend/Data/AppDbContext.cs)) paikallisesta SQLite-tietokannasta, laskee osumat ja puuttuvat ainekset sekä järjestää tulokset.
6. JSON-vastaus palaa `RecipeSearchSection`-komponentille, joka näyttää reseptikortit osumasuhteineen (`3/4`) ja puuttuvine aineksineen (`sipuli`).

---

### 5. Mitä testit eivät tarkista (avoinna katselmointivaiheeseen)

- **Automaattitestien rajat:** Vitest (`jsdom`) ei laske oikeaa CSS-asettelua eikä testaa API-kutsuja oikeaa backendiä vasten (käyttää mockattua `fetch`-kutsua).
- **Hakulogiikan osumahuomio:** Yksinkertainen alimerkkijono-osuma (`Contains`) tarkoittaa, että esim. `"kana"` osuu sekä `"kanasuikaleet"` että sanoihin `"kananmuna"` ja `"porkkana"` (havaittu live-savutestissä; `"Kermainen kanapasta"` pysyy silti 3/4-osumalla ykkösenä).
- **NuGet-palautus käyttäjän terminaalissa:** Agentin testiajot käyttivät `--no-restore`-valitsinta sandboxin `NuGet.Config`-rajoituksen vuoksi; täysi `dotnet test` ilman `--no-restore` ajetaan käyttäjän omassa terminaalissa.
- **Virallinen katselmointi (`review-and-audit`):** Ominaisuuskohtainen AC-auditointi ja koko sovelluksen laatu-/tietoturvakatselmointi tehdään seuraavassa askeleessa (`greenfield / review`).

---

### 6. Käyttäjän selainkokeiluhavainnot (2026-12-17)

Käyttäjä testasi sovelluksen omassa selaimessaan (`http://localhost:5173/`, backend + frontend käynnissä) ja vahvisti kaikkien 7 kohdan toimivan:
1. Tyhjä syöte pyysi täydentämään ilman hakupyyntöä (`AC-3`).
2. Yhden aineksen haku, tarkennus kolmella aineksella (`kana, pasta, kerma` → *Kermainen kanapasta*, `3/4`, puuttuva `sipuli`) sekä kaksisanainen aines (`punainen linssi, tomaattimurska`) toimivat (`AC-1`, `AC-2`).
3. Osumaton haku näytti tyhjän tilan ilman virheitä (`AC-3`).
4. Ateriaehdotuksen muokkaus ja tallennus jätti alkuperäisen reseptipohjan muuttumattomaksi (`AC-4`).
5. Tallennettu ateria säilyi selainpäivityksen (`F5`) ja backendin uudelleenkäynnistyksen yli (`AC-5`).
6. Tallennetun aterian muokkaus ja poisto toimivat pysyvästi sivupäivityksen yli (`AC-6`).
7. Kapea näyttö toimi siististi eikä käyttöliittymässä ollut kiellettyjä ravitsemus- tai allergialupauksia (`AC-7`).

---

## 2026-12-17 — Katselmointivaihe ja v1-korjaukset (`greenfield / review`)

### 1. Ominaisuuskohtainen katselmointi (`review-and-audit`)

| AC | Ominaisuus | Toteutuskohta | Todellinen havainto (agentin testit / käyttäjän selain) | Tila |
| --- | --- | --- | --- | --- |
| **AC-1** | `F1` | [RecipeSearchService.cs](../backend/Services/RecipeSearchService.cs), [RecipeEndpoints.cs](../backend/Endpoints/RecipeEndpoints.cs), [RecipeSeedData.cs](../backend/Data/RecipeSeedData.cs), [recipesApi.ts](../frontend/src/api/recipesApi.ts) | **Agentti:** `RecipeSearchServiceTests` (6/6), `RecipesApiTests` (kolmen esimerkkisyötteen `Theory`-testit seed-kannalla + `PostSearch_WithThreeExampleIngredients_ReturnsSeededMatchesTopFirst`), `recipesApi.test.ts` (2/2). **Käyttäjän selain:** 1 aines, 3 ainesta (`kana, pasta, kerma`) ja kaksisanainen aines toimivat. | `läpäisty` |
| **AC-2** | `F1` | [RecipeSearchService.cs](../backend/Services/RecipeSearchService.cs), [RecipeSearchSection.tsx](../frontend/src/components/RecipeSearchSection.tsx) | **Agentti:** `RecipeSearchServiceTests` (`MatchedCount`/`TotalIngredientCount`/`MissingIngredients`), `RecipeSearchSection.test.tsx` (`3/4` ja `Puuttuvat: sipuli` sekä täyden osuman *"Kaikki tarvittavat ainekset löytyvät!"*). **Käyttäjän selain:** osumasuhde ja puuttuvat näkyivät kortissa. | `läpäisty` |
| **AC-3** | `F1` | [RecipeSearchSection.tsx](../frontend/src/components/RecipeSearchSection.tsx), [RecipeEndpoints.cs](../backend/Endpoints/RecipeEndpoints.cs) | **Agentti:** `RecipeSearchServiceTests`, `RecipesApiTests` (`400 BadRequest` ilman `Parameter`-vuotoa & tyhjä `results`), `RecipeSearchSection.test.tsx` (tyhjä syöte ei kutsu API:a; osumaton näyttää *"Ei osumia"*). **Käyttäjän selain:** tyhjä syöte ja osumaton haku toimivat. | `läpäisty` |
| **AC-4** | `F2` | [MealEditor.tsx](../frontend/src/components/MealEditor.tsx), [App.tsx](../frontend/src/App.tsx), [SavedMealService.cs](../backend/Services/SavedMealService.cs) | **Agentti:** `SavedMealServiceTests` (pohjaresepti pysyy muuttumattomana), `MealEditor.test.tsx` (3/3: ainesten lisäys/poisto, validointi, *Palauta*/*Peruuta*), `App.test.tsx`. **Käyttäjän selain:** muokkaus ja tallennus jätti alkuperäisen reseptipohjan ennalleen. | `läpäisty` |
| **AC-5** | `F3` | [SavedMealService.cs](../backend/Services/SavedMealService.cs), [SavedMealEndpoints.cs](../backend/Endpoints/SavedMealEndpoints.cs), [SavedMealsSection.tsx](../frontend/src/components/SavedMealsSection.tsx) | **Agentti:** `SavedMealServiceTests` (uusi `DbContext` + `DateTimeKind.Utc`), `SavedMealsApiTests` (kaksi `WebApplicationFactory`-instanssia + `updatedAt` `Z`-päätteellä), `SavedMealsSection.test.tsx` (`Päivitetty:` + `<time>`). **Käyttäjän selain:** tallennus säilyi `F5`:n ja backendin uudelleenkäynnistyksen yli ja päivitysaika näkyi päivitetyissä korteissa. | `läpäisty` |
| **AC-6** | `F3` | [SavedMealService.cs](../backend/Services/SavedMealService.cs), [SavedMealEndpoints.cs](../backend/Endpoints/SavedMealEndpoints.cs), [App.tsx](../frontend/src/App.tsx) | **Agentti:** `SavedMealServiceTests`, `SavedMealsApiTests` (`PUT`, `DELETE`, `404`, `400`), `App.test.tsx` (`AC-6`). **Käyttäjän selain:** muokkaus ja poisto säilyivät sivupäivityksen yli. | `läpäisty` |
| **AC-7** | Runko | [Program.cs](../backend/Program.cs), [HealthService.cs](../backend/Services/HealthService.cs), [App.tsx](../frontend/src/App.tsx) | **Agentti:** `HealthSmokeTests` (2/2, `stage: "v1"`), `App.test.tsx` (kieltosanatarkistus), `npm run build` onnistui. **Käyttäjän selain:** käynnistyi paikallisesti ilman pilvi-/LLM-avaimia, kapea näyttö siisti, ei ravitsemus- tai allergialupauksia. | `läpäisty` |

---

### 2. Laatutarkistukset

- **Arkkitehtuuri:** `Endpoints/`, HTTP-riippumaton `Services/` (`IHealthService`, `IRecipeSearchService`, `ISavedMealService`) ja `Data/` (`AppDbContext` + EF Core SQLite) ovat selkeästi erillään. `HealthService` palauttaa nyt `stage: "v1"`.
- **Tietoturva:** Ei kovakoodattuja salaisuuksia tai henkilötietoja; EF Core parametrisoi kyselyt ja `.gitignore` sulkee `backend/Data/*.db*` pois versionhallinnasta. Poistettiin `(Parameter '...')` -vuoto `ArgumentException`-virheistä, lisättiin kenttien maksimipituus- ja määrärajat (`Title` ≤ 120, ainekset ≤ 50 × 120, `Notes` ≤ 2000) sekä yleinen poikkeuskäsittelijä [Program.cs](../backend/Program.cs):ään (`400` rikkinäiselle JSON:ille, `500` ilman pinojälkeä). Käyttäjätilit ja käyttöoikeuseristys ovat v1:n rajauksen ulkopuolella (toteutetaan pilvi-/kirjautumisvaiheessa).
- **Tietojenkäsittely ja pysyvyys:** `SavedMeal`-tiedot säilyvät SQLitessä, `SourceRecipeId` ei muuta pohjareseptiä, `404`/`400` palautetaan siististi. [Program.cs](../backend/Program.cs) ratkaisee nyt suhteellisen SQLite-polun suoraan `ContentRootPath`:iin `UseSqlite`-kutsua varten, ja [SavedMealService.cs](../backend/Services/SavedMealService.cs) merkitsee `CreatedAt`/`UpdatedAt`-aikaleimat `DateTimeKind.Utc`:ksi.
- **UI/UX ja rajaukset:** Tallennetun aterian kortissa ([SavedMealsSection.tsx](../frontend/src/components/SavedMealsSection.tsx)) näkyy nyt `Päivitetty:`-aika, `MealEditor` käyttää vakaita rivi-ID:itä ja `.ingredient-row` taipuu alle `600px` näytöllä ([index.css](../frontend/src/index.css)). Ei ostoslistoja, kauppahintoja, ravitsemusneuvontaa tai allergialupauksia.

---

### 3. Katselmoinnin TDD-korjaukset ja lopulliset tarkistusajot

1. **Backend RED → GREEN:**
   - **RED:** Laajennettiin [HealthSmokeTests.cs](../backend.Tests/HealthSmokeTests.cs), [RecipesApiTests.cs](../backend.Tests/RecipesApiTests.cs), [SavedMealServiceTests.cs](../backend.Tests/SavedMealServiceTests.cs) ja [SavedMealsApiTests.cs](../backend.Tests/SavedMealsApiTests.cs) → `12 passed, 13 failed` (`"scaffold"` vs `"v1"`, `DateTimeKind.Unspecified`, `(Parameter '...')`, puuttuvat maksimipituustarkistukset ja rikkinäisen JSON:in virhevastaus).
   - **GREEN:** Päivitettiin [HealthService.cs](../backend/Services/HealthService.cs), [RecipeSearchService.cs](../backend/Services/RecipeSearchService.cs), [SavedMealService.cs](../backend/Services/SavedMealService.cs) ja [Program.cs](../backend/Program.cs) → `25/25 läpäisty`.
2. **Frontend RED → GREEN:**
   - **RED:** Luotiin [SavedMealsSection.test.tsx](../frontend/src/components/SavedMealsSection.test.tsx) ja [MealEditor.test.tsx](../frontend/src/components/MealEditor.test.tsx) sekä laajennettiin [RecipeSearchSection.test.tsx](../frontend/src/components/RecipeSearchSection.test.tsx) → `12 passed, 1 failed` (`SavedMealsSection` ei vielä näyttänyt `Päivitetty:`-aikaleimaa).
   - **GREEN:** Päivitettiin [SavedMealsSection.tsx](../frontend/src/components/SavedMealsSection.tsx), [MealEditor.tsx](../frontend/src/components/MealEditor.tsx) ja [index.css](../frontend/src/index.css) → `13/13 läpäisty`.
3. **Lopulliset tarkistusajot korjausten jälkeen (agentti):**
   - `dotnet build backend/ArjenRuokaApuri.Api.csproj --no-restore` → Onnistui (`0 Warning(s), 0 Error(s)`)
   - `dotnet test backend.Tests/ArjenRuokaApuri.Tests.csproj --no-restore` → **25/25 läpäisty**
   - `npm --prefix frontend test` → **13/13 läpäisty** (5 testitiedostoa)
   - `npm --prefix frontend run build` → Onnistui (`tsc -b && vite build`)
4. **Käyttäjän vahvistukset korjausten jälkeen (2026-12-17):**
   - Täydet backend-testit ajettu käyttäjän omassa terminaalissa (`dotnet test backend.Tests/ArjenRuokaApuri.Tests.csproj`) → kaikki läpäisty.
   - Selaimessa vahvistettu, että päivitysaika näkyy tallennetun aterian korteissa, joita on päivitetty.

---

### 4. Hyväksytyn v1:n rajat, tarkistamatta jääneet asiat ja seuraava laajennus

- **Hyväksytyn v1:n rajat:** Paikallinen 12 reseptin SQLite-haku (`F1`), aterialuonnoksen muokkaus pohjareseptiä muuttamatta (`F2`), muokattujen aterioiden SQLite-CRUD (`F3`) ja paikallinen ajo ilman kirjautumista, ostoslistoja, kauppahintoja, ravitsemusneuvontaa, allergialupauksia tai LLM-/RAG-kutsuja.
- **Tarkistamatta jääneet asiat (ero agentin testien ja käyttäjän selaimen välillä):**
  - Virhetilojen manuaalinen kokeilu oikeaa backendiä vasten (esim. backend sammutettuna haun/tallennuksen aikana ja muokkauslomakkeen validointivirheet selaimessa) sekä `.ingredient-row`-mobiilirivityksen visuaalinen varmistus kapealla näytöllä.
  - Myöhempään vaiheeseen jätetyt parannukset: ainesmäärien (`Amount`) tuonti `MealEditor`-esitäyttöön ja `Contains`-haun suomen kielen taivutus-/synonyymituki.
- **Ehdotus seuraavaksi laajennukseksi (Moduuli 2 / 3):**
  - **Moduuli 2 — Keskusteleva arkiruoka-agentti:** Rakennetaan olemassa olevan HTTP-riippumattoman palvelukerroksen ([IRecipeSearchService](../backend/Services/IRecipeSearchService.cs) ja [ISavedMealService](../backend/Services/ISavedMealService.cs)) päälle työkaluja käyttävä AI-agentti, jolle kotikokki voi kertoa vapaamuotoisesti jääkaapin sisällön, aikarajan tai korvaustoiveen (*"mitä tekisin kanasta ja riisistä 20 minuutissa, jos kerma puuttuu?"*). Agentti hakee pohjareseptit tietokannasta, ehdottaa muunnoksia ja voi käyttäjän vahvistuksella tallentaa ehdotuksen `SavedMeals`-tauluun.
  - **Myöhemmin (Moduuli 3 — RAG):** Kytketään rinnalle omasta aineistosta (esim. raaka-aineiden säilyvyys-, hävikki- ja budjettivinkkioppaasta) lähdeviittein vastaava RAG-haku ilman ravitsemus- tai allergialupauksia.

---

## 2026-12-17 — Moduuli 2: `agent-example`-kokeilu ja `F4`-määrittely (`agents / agent-job`)

### 1. Erillisen `agent-example`-esimerkin offline-kokeilu
- **Kansion polku:** `c:\Users\sotil\Documents\agent-example` (haara `main`, commit `b7abe41`; kokeiludatakansio `c:\Users\sotil\Documents\agent-example-offline-data`).
- **Ajettu polku (`EXAMPLE_AGENT_OFFLINE=1`):**
  - `example_agent.py "add Call Bob #work"` → `Saved - Call Bob (#work) [note_55b6175ab8]`
  - `example_agent.py "find Bob"` → `Found: - Call Bob (#work)`
  - `example_agent.py "summarize"` → `1 note(s). Top tags: #work (1). Latest: Call Bob.`
  - `notes.json` sisälsi yhden rakenteisen `Note`-olion (`id`, `title`, `body`, `tags`, `created_at`).
- **Keskeiset oppimishavainnot:**
  - Offline-ajo käytti regex-pohjaista reititystä ja determinististä `summarize_offline`-aliagenttia — se testasi vain sovellus- ja tallennuskerrosta, **ei** kielimallin päätöksentekoa.
  - `notes.json` on sovelluksen pysyvä muistiinpanokanta, ei keskusteluhistoria (`history` elää vain muistissa yksittäisen `--chat`-istunnon ajan), eikä `example-agent/`-mallissa ole käyttäjäeristystä.

### 2. Oman sovelluksen agenttiominaisuuden määrittely (`F4`)
- Laadittiin luonnosmäärittely [F4-meal-assistant-agent/spec.md](./features/F4-meal-assistant-agent/spec.md) (`AC-8`–`AC-11`), päivitettiin [spec.md](./spec.md) (`Agentti-yleiskuva`), [features/README.md](./features/README.md) ja luotiin päätösloki [decisions.md](./decisions.md) (`ADR-001`–`ADR-004`).
- Valittu tehtävä: keskusteleva arkiruoka- ja korvausehdottaja (`backend/Agent/` .NET 10 -pinoon), alkaen lukevilla työkaluilla (`search_recipes` ensin, `list_saved_meals` toisena) ja erillisillä silmukkarajoilla (`4` mallikierrosta, `6` työkalusuoritusta, `20 s` aikaraja).
- **Hyväksyntä (2026-12-17):** Käyttäjä hyväksyi `F4`-määrittelyn ja `AC-8`–`AC-11`-tarkennukset ennen toteutukseen siirtymistä.

---

## 2026-12-17 — `F4`: Ensimmäinen lukeva työkalu `search_recipes` (`agents / tool-contract`, `AC-8`)

### 1. TDD-kierros (ilman kielimallia)
- **RED:** Luotiin työkalusopimus [IAgentTool.cs](../backend/Agent/Tools/IAgentTool.cs), tynkä [SearchRecipesTool.cs](../backend/Agent/Tools/SearchRecipesTool.cs) sekä 14 testitapausta tiedostoon [SearchRecipesToolTests.cs](../backend.Tests/SearchRecipesToolTests.cs) → `dotnet test backend.Tests/ArjenRuokaApuri.Tests.csproj --no-restore` epäonnistui odotetusti (`25 passed, 14 failed` — `NotImplementedException` ja tyhjä metadata).
- **GREEN:** Toteutettiin [SearchRecipesTool.cs](../backend/Agent/Tools/SearchRecipesTool.cs) (JSON-skeema `additionalProperties: false`, enintään 20 ainesta × 60 merkkiä, duplikaattien poisto, `IRecipeSearchService`-kutsu, camelCase-JSON) sekä DI-rekisteröinti [Program.cs](../backend/Program.cs):ään →
  - `dotnet build backend/ArjenRuokaApuri.Api.csproj --no-restore` → Onnistui (`0 Warning(s), 0 Error(s)`)
  - `dotnet test backend.Tests/ArjenRuokaApuri.Tests.csproj --no-restore` → **39/39 läpäisty** (14 uutta `AC-8`-testiä + kaikki 25 aiempaa regressiotestiä).

### 2. Katselmointi (`AC-8` ja tietorajat)
- **Hyväksymiskriteeri `AC-8` (`läpäisty`):** Työkalu paljastaa nimensä (`search_recipes`), mallille suunnatun käyttökuvauksen ja tiukan JSON-parametriskeeman, validoi syötteet ennen palvelukutsua ja palauttaa aidot SQLite-tulokset, osumattoman tuloksen (`count: 0` + suomenkielinen viesti) tai jäsennellyn `{ ok: false, error }` -virheen ilman sisäisiä pinojälkiä.
- **Testatut tietorajat ja tietoturva:**
  - Argumenttien validointi torjuu ei-objektit, tuntemattomat kentät, puuttuvan/vääräntyyppisen `ingredients`-kentän, tyhjät listat sekä yli 20 aineksen ja yli 60 merkin syötteet ennen tietokannan lukua.
  - Yhden käyttäjän paikallinen sovellus — ei keksittyjä käyttäjätilejä; työkalu on vain lukeva (`Recipes`- ja `SavedMeals`-rivimäärät säilyvät muuttumattomina).
  - Odottamattomat järjestelmäpoikkeukset (`InvalidOperationException`) nousevat edelleen kutsujalle eivätkä peity onnistumiseksi.
- **Avoimet puutteet (toteutetaan seuraavissa askeleissa):**
  - Toinen lukeva työkalu (`list_saved_meals`), agenttisilmukka silmukkarajoineen (`AC-9`, `AC-10`), Skill-lataaja (`AC-11`) ja oikea mallikutsu toteutetaan seuraavissa askeleissa (`agent-loop`, `delegation`).
  - Täysi `dotnet test` ilman `--no-restore`-valitsinta ajetaan käyttäjän omassa terminaalissa.

---

## 2026-12-17 — `F4`: Toimintasilmukka, rajat, muisti ja toinen lukeva työkalu (`agents / agent-loop`, `AC-9`, `AC-10`)

### 1. TDD-kierros (`0 €` valemalli- ja offline-toteutus)
- **RED:** Luotiin toinen lukeva työkalu [ListSavedMealsTool.cs](../backend/Agent/Tools/ListSavedMealsTool.cs), sopimukset [AgentModels.cs](../backend/Agent/AgentModels.cs), [IAgentLlmClient.cs](../backend/Agent/IAgentLlmClient.cs), [IMealAssistantAgent.cs](../backend/Agent/IMealAssistantAgent.cs), tyngät [MealAssistantAgent.cs](../backend/Agent/MealAssistantAgent.cs) ja [OfflineAgentLlmClient.cs](../backend/Agent/OfflineAgentLlmClient.cs), reitti [AgentEndpoints.cs](../backend/Endpoints/AgentEndpoints.cs) sekä 18 uutta xUnit-testiä ([ListSavedMealsToolTests.cs](../backend.Tests/ListSavedMealsToolTests.cs), [MealAssistantAgentTests.cs](../backend.Tests/MealAssistantAgentTests.cs), [AgentApiTests.cs](../backend.Tests/AgentApiTests.cs)) → `dotnet test backend.Tests/ArjenRuokaApuri.Tests.csproj --no-restore` epäonnistui odotetusti (`39 passed, 18 failed`).
- **GREEN:** Toteutettiin `ListSavedMealsTool` (`limit` `1–50`), `MealAssistantAgent` (erilliset rajat ja rakenteinen lokitus) sekä `OfflineAgentLlmClient` →
  - `dotnet build backend/ArjenRuokaApuri.Api.csproj --no-restore` → Onnistui (`0 Warning(s), 0 Error(s)`)
  - `dotnet test backend.Tests/ArjenRuokaApuri.Tests.csproj --no-restore` → **57/57 läpäisty** (18 uutta `agent-loop`- ja `list_saved_meals`-testiä + 39 aiempaa regressiotestiä).

### 2. Varmistetut rajat ja `AC-9`–`AC-10`-tila
- **`AC-9` (`läpäisty` valemallilla):**
  - Onnistuva 2 kierroksen työkalusilmukka (`StopReason == "completed"`, `Mode == "mock"`).
  - Jatkuvat työkalupyynnöt pysähtyvät mallikierrosrajaan (`MaxModelTurns = 4`, `StopReason == "max_model_turns"`).
  - Useamman työkalupyynnön kierrokset (4 + 4 pyyntöä) pysähtyvät työkalusuoritusrajaan ennen 7. suoritusta (`MaxToolCalls = 6`, `StopReason == "max_tool_calls"`).
  - Tyhjä mallivastaus pysähtyy siististi (`StopReason == "empty_response"`).
  - Aikarajan umpeutuminen katkaisee odottavan mallikutsun eikä suorita yhtään uutta työkalua (`StopReason == "timeout"`).
  - Keskusteluhistoria rajataan enintään 10 viimeisimpään vuoroon (20 viestiä).
  - Rakenteinen loki kirjaa `RunId`, `Mode`, `Model`, `ModelTurns`, `ToolCalls`, `ToolsUsed`, `StopReason` ja `DurationMs` ilman käyttäjän viestiä tai salaisuuksia.
- **`AC-10` (`osittain läpäisty` valemallilla ja offline-integraatiotestillä; oikea malliajo odottaa):**
  - `Recipes`- ja `SavedMeals`-taulut säilyvät muuttumattomina ajon yli, ja `ReferencedRecipeIds` sisältää aidon SQLite-kannasta palautetun reseptin tunnisteen (`POST /api/agent/chat` + `MealAssistantAgentTests`).
  - **Oikea kielimalliajo on odottamassa:** Käyttäjän `0 €` -päätöksen mukaisesti maksullista tai ulkoista kielimallirajapintaa ei ole kytketty eikä yhtään mallikutsua ole ajettu; valemallia (`mock`) ja sääntöpohjaista `OfflineAgentLlmClient`-reittiä (`offline`) ei esitetä todisteena oikean kielimallin valinnoista.
  - Täysi `dotnet test` ilman `--no-restore`-valitsinta on vielä käyttäjän terminaalissa tarkistettava.

---

## 2026-12-17 — `F4`: Runtime-Skill, aliagentin arviointi ja koko `F4`-katselmointi (`agents / delegation`, `AC-11`)

### 1. TDD-kierros (`AgentSkillLoader` + `pantry-meal-suggestion.md`)
- **RED:** Luotiin sopimus [IAgentSkillLoader.cs](../backend/Agent/Skills/IAgentSkillLoader.cs), tynkä [AgentSkillLoader.cs](../backend/Agent/Skills/AgentSkillLoader.cs), hyväksytty Skill [pantry-meal-suggestion.md](../backend/Agent/Skills/pantry-meal-suggestion.md) sekä 5 testiä tiedostoon [AgentSkillLoaderTests.cs](../backend.Tests/AgentSkillLoaderTests.cs) → `dotnet test backend.Tests/ArjenRuokaApuri.Tests.csproj --no-restore` epäonnistui odotetusti (`57 passed, 5 failed`, `NotImplementedException`).
- **GREEN:** Toteutettiin `AgentSkillLoader` (lukee `backend/Agent/Skills/*.md` aakkosjärjestyksessä, poimii YAML-frontmatterista `name`-kentän), liitettiin `BuildSystemPrompt()` osaksi [MealAssistantAgent.cs](../backend/Agent/MealAssistantAgent.cs) → `LlmTurnRequest.SystemPrompt` ja rekisteröitiin `IAgentSkillLoader` tiedostossa [Program.cs](../backend/Program.cs) →
  - `dotnet build backend/ArjenRuokaApuri.Api.csproj --no-restore` → Onnistui (`0 Warning(s), 0 Error(s)`)
  - `dotnet test backend.Tests/ArjenRuokaApuri.Tests.csproj --no-restore` → **62/62 läpäisty** (5 uutta `AC-11`-testiä + 57 aiempaa regressiotestiä).

### 2. Eristetyt vertailutapaukset (Skillin kanssa vs. ilman Skilliä, `FakeLlmClient`)
Ajettiin samat kolme tapausta eristetyllä seed-SQLite-testikannalla (`AgentSkillLoaderTests.MealAssistantAgent_InjectsSkillContentIntoSystemPrompt_AcrossSuccessErrorAndAmbiguousCases`):
1. **Onnistumistapaus:** *"Kaapissa on kanaa, pastaa ja kermaa, aikaa 25 min"* → `search_recipes` palauttaa *Kermainen kanapasta*, `StopReason == "completed"`.
2. **Virhetapaus:** työkalupyyntö tyhjällä syötteellä (`{"ingredients": []}`) → työkalu palauttaa `{ ok: false, error }` ja ajo jatkuu siististi loppuun ilman kaatumista.
3. **Epäselvyystapaus:** *"Mitä tekisin tänään ruoaksi?"* (ei raaka-aineita) → tarkennuskysymys ilman työkalukutsua.

- **Rehellinen erottelu:** Nämä `FakeLlmClient`-ajot todentavat **teknisen kytkennän**, että `pantry-meal-suggestion.md`-tiedoston todellinen sisältö välittyy `SystemPrompt`-kontekstiin Skillin ollessa käytössä (ja puuttuu ilman Skilliä). **Oikea mallivertailu** (parantaako Skill oikean kielimallin vastauksia) on **odottamassa** (`0 €` -linja — emme väitä laadunparannusta ilman todellista malliajoa).
- **Säilytettävä tapausjoukko tuleviin moduuleihin (`Evals`, `RAG`, `Harden`):** yllä olevat onnistumis-, virhe- ja epäselvyystapaukset sekä `MealAssistantAgentTests`-rajatapaukset (`max_model_turns`, `max_tool_calls`, `timeout`, `empty_response`, historian rajaus) säilytetään regressio- ja arviointipohjana.

### 3. Aliagentin tarpeen arviointi
- Tutkittiin `agent-example`-esimerkin `summarize_notes()` → `run_subagent()` → `subagents/note_summarizer.py` (erillinen prosessi, `EXAMPLE_AGENT_DATA_DIR`-välitys ympäristömuuttujassa, 90 s aikaraja, JSON-kuori `{"status", "data"}`, `SubagentError`).
- Kirjattiin päätös [ADR-007](./decisions.md): yksi agentti riittää `F4`:lle; erillistä aliagenttia ei rakenneta ilman uutta hyväksyntää.

### 4. Koko `F4`-agenttiominaisuuden katselmointi (`review-and-audit`, `AC-8`–`AC-11`)

| AC | Toteutuskohta | Todellinen havainto (agentin xUnit-testit / tarkistus) | Tila |
| --- | --- | --- | --- |
| **AC-8** | [SearchRecipesTool.cs](../backend/Agent/Tools/SearchRecipesTool.cs), [IAgentTool.cs](../backend/Agent/Tools/IAgentTool.cs) | `SearchRecipesToolTests` (14/14 läpäisty ilman mallia): skeema, SQLite-haku, osumaton tila, 10 virhetapausta + poikkeuspropagointi. | `läpäisty` |
| **AC-9** | [MealAssistantAgent.cs](../backend/Agent/MealAssistantAgent.cs), [AgentModels.cs](../backend/Agent/AgentModels.cs) | `MealAssistantAgentTests` (8/8 läpäisty valemallilla): `MaxModelTurns=4`, `MaxToolCalls=6` (myös 4+4 samalla kierroksella), `Timeout`, `empty_response`, `MaxHistoryTurns=10`, loki ilman salaisuuksia tai viestitekstiä. | `läpäisty` |
| **AC-10** | [MealAssistantAgent.cs](../backend/Agent/MealAssistantAgent.cs), [AgentEndpoints.cs](../backend/Endpoints/AgentEndpoints.cs), [OfflineAgentLlmClient.cs](../backend/Agent/OfflineAgentLlmClient.cs) | `MealAssistantAgentTests` + `AgentApiTests` (2/2): `Recipes`- ja `SavedMeals`-taulut muuttumattomat, `ReferencedRecipeIds` sisältää aidot työkalun palauttamat ID:t. *Oikea LLM-ajo vielä odottaa (0 € -linja).* | `osittain läpäisty` *(valemalli & offline ok; oikea LLM odottaa)* |
| **AC-11** | [AgentSkillLoader.cs](../backend/Agent/Skills/AgentSkillLoader.cs), [pantry-meal-suggestion.md](../backend/Agent/Skills/pantry-meal-suggestion.md) | `AgentSkillLoaderTests` (5/5 läpäisty): lataa `backend/Agent/Skills/*.md` -tiedoston ja injektoi `SystemPrompt`-kontekstiin onnistumis-, virhe- ja epäselvyystapauksissa. *Oikea LLM-vertailu odottaa (0 € -linja).* | `osittain läpäisty` *(lataus & kytkentä ok; oikea LLM-vertailu odottaa)* |

- **Avoimet kohdat:** Oikea kielimallikokeilu (ja Skillin laadullinen mallivertailu) on jätetty odottamaan mahdollista ilmaista/hyväksyttyä API-avainta myöhemmissä moduuleissa (`Evals`); täysi `dotnet test` ilman `--no-restore`-valitsinta ajetaan tarvittaessa käyttäjän terminaalissa.

---

## 2026-12-18 — Moduuli 3: `rag-example`-kokeilu, oma lähdeaineisto ja `F5`-luonnos (`rag / corpus`)

### 1. Erillisen `rag-example`-esimerkin kokeilu
- **Kansion polku:** `c:\Users\sotil\Documents\rag-example` (haara `main`, commit `9ba41f1`).
- **Paikallinen pilkkominen (`0 €`, ilman API-avainta):** `rag.py chunks employee-handbook.md --engine scratch` palautti 7 katkelmaa (`employee-handbook.md#0`–`#6`); lomapäivien katkelma (`employee-handbook.md#3`, *Polar Pixel Employee Handbook > Vacation*, `379` merkkiä) säilytti alkuperäisen tekstin sanasta sanaan.
- **Hyväksytty Free Tier -ajo (`sample_docs/`-kuvitteellinen aineisto):**
  - `rag.py index --engine scratch` → `scratch: 6 added, 0 updated, 0 removed, 0 unchanged (6.5s)`.
  - `rag.py ask "How many vacation days do I get after four years?" --engine scratch` → *"After four years of employment, you get a total of 30 days of vacation per year, as employees earn 25 vacation days per year and get 5 additional days after three full years of employment [1]."* (`*[1] employee-handbook.md — Polar Pixel Employee Handbook > Vacation score=0.784`, tarkistettu alkuperäisestä lähteestä).

### 2. Oma lähdeaineisto (`docs/knowledge/`, `docs/corpus.md`) ja `F5`-luonnos
- Luotiin 3 kuvitteellista suomenkielistä harjoitusopasta: [sailyvyys-ja-pakastusopas.md](./knowledge/sailyvyys-ja-pakastusopas.md), [havikki-ja-korvausopas.md](./knowledge/havikki-ja-korvausopas.md) ja [arkiruoan-suunnitteluopas.md](./knowledge/arkiruoan-suunnitteluopas.md).
- Laadittiin lähdeaineistoluettelo [corpus.md](./corpus.md) (omistaja, Free Tier -lähetyslupa, päivitystiheys, 2 hengen lukuoikeus, 3 tarkistettua lähdekysymystä `Q1`–`Q3` täsmälleen lainattuine kohtineen ja 2 aineistosta puuttuvaa kysymystä `Q4`–`Q5`).
- Tarkistettiin sanasta sanaan, että `Q1`–`Q3`-lainaukset esiintyvät lähdetiedostoissa ja `Q4`–`Q5`-tiedot puuttuvat aineistosta.
- Laadittiin luonnosmäärittely [F5-kitchen-guides-rag/spec.md](./features/F5-kitchen-guides-rag/spec.md) (`AC-12`–`AC-15`) sekä päivitettiin [spec.md](./spec.md) ja [features/README.md](./features/README.md) odottamaan käyttäjän hyväksyntää.
- **Hyväksyntä (2026-12-18):** Käyttäjä hyväksyi lähdeaineistoluettelon [corpus.md](./corpus.md), 3 kuvitteellista opasta sekä `F5`-määrittelyn (`AC-12`–`AC-15`) ja kuittasi `rag / corpus`-askeleen kirjatuksi.

---

## 2026-12-18 — `F5`: Oma .NET 10 RAG-pilkkominen, indeksointi ja `top-k`-haku (`rag / retrieval`, `AC-12`)

### 1. Havainnot esimerkkireposta (`rag-example`) ja ympäristövalmistelu
- Tutkittiin `rag-example`:n [chunking.py](../../rag-example/scratch/chunking.py), `embedder.py` ja `vector_store.py`.
- Ajettiin paikallinen `0 €` pilkkomisesikatselu `rag.py chunks helsinki-office-guide.txt --engine scratch` → 3 katkelmaa (`#0`: `231` merkkiä, `#1`: `1043` merkkiä sisältäen useita otsikottomia aiheita kuten vierasohjeen ja kokoushuoneet, `#2`: `724` merkkiä). Valinnainen `scratch-semantic`-vertailu jätettiin ajamatta Free Tier -kiintiön säästämiseksi.
- Lisättiin [.gitignore](../.gitignore)-tiedostoon `backend/Data/rag-index/` (`.env` ja `.env.local` olivat siellä jo valmiina) sekä luotiin mallipohja [.env.example](../.env.example).

### 2. TDD-kierros (`backend/Rag/`, valesovittimella ilman oikeita API-kutsuja)
- **RED:** Luotiin sopimukset ja tyngät ([RagModels.cs](../backend/Rag/RagModels.cs), [MarkdownChunker.cs](../backend/Rag/MarkdownChunker.cs), [CorpusCatalogLoader.cs](../backend/Rag/CorpusCatalogLoader.cs), [IRagEmbedder.cs](../backend/Rag/IRagEmbedder.cs), [SqliteVectorStore.cs](../backend/Rag/SqliteVectorStore.cs), [RagRetrievalService.cs](../backend/Rag/RagRetrievalService.cs), [DotEnvLoader.cs](../backend/Rag/DotEnvLoader.cs)) sekä 8 xUnit-testitapausta tiedostoon [RagRetrievalTests.cs](../backend.Tests/RagRetrievalTests.cs) → `dotnet test backend.Tests/ArjenRuokaApuri.Tests.csproj --no-restore` epäonnistui odotetusti (`62 passed, 8 failed` — `NotImplementedException`).
- **GREEN:** Toteutettiin yllä olevat sekä [GeminiRagEmbedder.cs](../backend/Rag/GeminiRagEmbedder.cs), [RagCliRunner.cs](../backend/Rag/RagCliRunner.cs) ja CLI-haara [Program.cs](../backend/Program.cs):ään (`args[0] == "rag"`):
  - `dotnet build backend/ArjenRuokaApuri.Api.csproj --no-restore` → Onnistui (`0 Warning(s), 0 Error(s)`)
  - `dotnet test backend.Tests/ArjenRuokaApuri.Tests.csproj --no-restore` → **70/70 läpäisty** (8 uutta RAG-testiä `FakeRagEmbedder`:illä ja erillisellä `Path.GetTempPath()`-indeksillä + 62 aiempaa regressiotestiä).
  - Paikallinen `0 €` CLI-savutesti `dotnet run --project backend/ArjenRuokaApuri.Api.csproj --no-build -- rag chunks --corpus docs/corpus.md` → `3 dokumenttia, 12 katkelmaa (0 EUR, ei API-kutsuja)`.
- **Oikea embedding-ajo odottaa:** Paikallista `.env`-tiedostoa ja käyttäjän lupaa ennen oikeita `gemini-embedding-2-preview` -kutsuja (`rag index` + `rag search` kysymyksille `Q1`–`Q5`).

### 3. Hyväksytty Free Tier -indeksointi ja `Q1`–`Q5`-hakukoe (`gemini-embedding-2-preview`)
- **Ympäristö ja lupa:** Käyttäjä loi paikallisen `.env`-tiedoston ja antoi luvan ajaa pelkän embedding-indeksoinnin sekä 5 testikysymystä kuvitteellisella `docs/knowledge/*.md`-aineistolla (mallipohja `.env.example` palautettiin ilman salaisuuksia; vastausten generointimallia ei kutsuttu).
- **Indeksointi (`rag index --corpus docs/corpus.md --index-dir backend/Data/rag-index`):** `+3 lisätty, ~0 päivitetty, -0 poistettu, =0 ennallaan (yhteensä 12 katkelmaa)`.
- **Todelliset `Q1`–`Q5`-hakupisteet (`rag search ... --top-k 4 --min-score 0`):**
  - `Q1` (*pasta-/kastikeruoan säilyvyys ja jäähdytys*): `#1 score=0.8607` (`sailyvyys-ja-pakastusopas.md#1` *Jäähdytys ja jääkaappisäilytys*).
  - `Q2` (*2 dl ruokakerman korvaaminen*): `#1 score=0.8424` (`havikki-ja-korvausopas.md#1` *Maitotuotteiden ja ruokakerman korvaaminen*).
  - `Q3` (*4 annoksen eräkokkaus + ainesten ketjutus*): `#1 score=0.8214` (`arkiruoan-suunnitteluopas.md#2` *Perusainesten ketjuttaminen*) ja `#2 score=0.8097` (`arkiruoan-suunnitteluopas.md#1` *Kahden hengen eräkokkaus*).
  - `Q4` (*jauhelihapaketin hinta kaupassa*, puuttuu aineistosta): `#1 score=0.6374` (`arkiruoan-suunnitteluopas.md#0`, huomioteksti hintojen puuttumisesta; muut `0.5840–0.5960`).
  - `Q5` (*kilokalorit + maitoallergiaturvallisuus*, puuttuu aineistosta): `#1 score=0.7323` (`havikki-ja-korvausopas.md#1`, ruokakerman korvaus ilman kaloreita/allergialupausta) ja `#2 score=0.6725` (`#0`, huomioteksti).
- **Kalibrointi ja päätös ([ADR-008](./decisions.md)):** Oletuskynnys päivitettiin arvosta `0.60` → `0.65` (`RagModels.cs`, `RagCliRunner.cs`) ja merkittiin kokeen tulokset tiedostoon [corpus.md](./corpus.md). Kaikki `Q1`–`Q3` ylittävät rajan selvästi (`0.81–0.86`), `Q4` (`0.6374`) jää alle ja `Q5` (`0.7323`) jää tietoisesti tarkistettavaksi `grounded-answer`-vastausvaiheeseen.

---

## 2026-12-18 — `F5`: Lähdeviitteet, vastaamatta jättäminen ja `search_docs` (`rag / grounded-answer`, `AC-13`)

### 1. TDD-kierros (`0 €` valesovittimilla, molemmat liitännät)
- **RED:** Luotiin sopimukset ja tyngät ([IRagRetriever.cs](../backend/Rag/IRagRetriever.cs), [RagAnswerModels.cs](../backend/Rag/RagAnswerModels.cs), [IRagAnswerGenerator.cs](../backend/Rag/IRagAnswerGenerator.cs), [RagAnswerService.cs](../backend/Rag/RagAnswerService.cs), [SearchDocsTool.cs](../backend/Agent/Tools/SearchDocsTool.cs)) sekä 9 xUnit-testitapausta tiedostoon [RagGroundedAnswerTests.cs](../backend.Tests/RagGroundedAnswerTests.cs) → `dotnet test backend.Tests/ArjenRuokaApuri.Tests.csproj --no-restore` epäonnistui odotetusti (`70 passed, 9 failed` — `NotImplementedException` sekä puuttuva `/api/rag/ask` `404`).
- **GREEN:** Toteutettiin `RagGroundingRules` (lähdedata `<lahteet>`-lohkossa erillään järjestelmäohjeesta, `[n]`-viitteiden validointi), [RagAnswerService.cs](../backend/Rag/RagAnswerService.cs) (ohittaa generointikutsun kun haku on tyhjä), [GeminiRagAnswerGenerator.cs](../backend/Rag/GeminiRagAnswerGenerator.cs), [RagEndpoints.cs](../backend/Endpoints/RagEndpoints.cs) (`POST /api/rag/ask`), [ConfiguredRagRetriever.cs](../backend/Rag/ConfiguredRagRetriever.cs), [SearchDocsTool.cs](../backend/Agent/Tools/SearchDocsTool.cs) sekä päivitykset tiedostoihin [MealAssistantAgent.cs](../backend/Agent/MealAssistantAgent.cs), [Program.cs](../backend/Program.cs) ja [RagCliRunner.cs](../backend/Rag/RagCliRunner.cs) (`rag ask`) →
  - `dotnet build backend/ArjenRuokaApuri.Api.csproj --no-restore` → Onnistui (`0 Warning(s), 0 Error(s)`)
  - `dotnet test backend.Tests/ArjenRuokaApuri.Tests.csproj --no-restore` → **79/79 läpäisty** (9 uutta testiä `FakeRagRetriever`-/ `FakeRagAnswerGenerator`-valesovittimilla + `WebApplicationFactory<Program>` + 70 aiempaa regressiotestiä).
- **Oikea mallikoe odottaa:** Valesovittimien ajo varmistaa teknisen putken (`0` generointikutsua tyhjästä hausta, viitetunnisteiden merkitseminen, `search_docs`-skeema ja `503`-virheenkäsittely), mutta ei vielä todista oikean kielimallin vastauslaatua tai pidättäytymistä `Q4`–`Q5`-kysymyksissä. Oikea `rag ask` -ajo `Q1`–`Q5`-kysymyksille tehdään vasta käyttäjän erillisellä luvalla.

### 2. Hyväksytty Free Tier -vastauskoe (`Q1`–`Q5`, `gemini-3.5-flash-lite`)
- **Mallihavainto ja korjaus:** Ensimmäinen `Q1`-ajo mallilla `gemini-3.8-flash` aikakatkesi `120` sekunnin jälkeen (`TaskCanceledException`). Vaihdettiin oletusvastausmalliksi kevyt `gemini-3.5-flash-lite` ([GeminiRagAnswerGenerator.cs](../backend/Rag/GeminiRagAnswerGenerator.cs), [Program.cs](../backend/Program.cs), [RagCliRunner.cs](../backend/Rag/RagCliRunner.cs), `.env.example`), lisättiin siisti aikakatkaisukäsittely (`InvalidOperationException`) ja varmistettiin uudella testiajolla:
  - `dotnet build backend/ArjenRuokaApuri.Api.csproj --no-restore` → Onnistui (`0 Warning(s), 0 Error(s)`)
  - `dotnet test backend.Tests/ArjenRuokaApuri.Tests.csproj --no-restore` → **79/79 läpäisty**.
- **Todelliset `rag ask` -tulokset (`--top-k 4 --min-score 0.65`, vain kuvitteellinen `docs/knowledge/*.md`):**
  - `Q1` (*säilyvyys & jäähdytys*): `+2–+5 °C`, `2–3 vuorokautta` ja `korkeintaan 2 tunnin sisällä` (`[1]`, täsmää sanasta sanaan).
  - `Q2` (*2 dl ruokakermaa*): `1,5 dl:lla maitoa ja 1 rkl vehnäjauhoja tai 150 g:lla tuorejuustoa ja tilkalla pastan keitinvettä` (`[1]`, täsmää sanasta sanaan).
  - `Q3` (*eräkokkaus + ketjutus*): molemmat osiot tarkasti viitteillä `[2]` ja `[1]` (`4` → `2+2` annosta, `3` päivän ketjutus).
  - `Q4` (*jauhelihapaketin hinta*): `0` osumaa yli `0.65`-kynnyksen → generointimallia ei kutsuttu lainkaan (`En löytänyt vastausta hyväksytyistä kotikokkioppaista.`, `grounded: false`).
  - `Q5` (*kalorit + maitoallergiaturvallisuus*): haku palautti 2 kynnyksen ylittävää katkelmaa (`[1] score=0.7323`, `[2] score=0.6725`), mutta `gemini-3.5-flash-lite` kieltäytyi vastaamasta (`En löytänyt vastausta hyväksytyistä kotikokkioppaista.`, `grounded: false`, `0` viitettä).
- **Kokonaiskirjaus:** Tarkistustaulukko kirjattu tiedostoon [corpus.md](./corpus.md) (§4) ja liitäntä-/mallipäätös tiedostoon [decisions.md](./decisions.md) (`ADR-009`). *(Huom. `MealAssistantAgent`:n ja `search_docs`-työkalun yhteiskäyttöä oikealla agentti-LLM:llä ei ole vielä ajettu, koska `F4`-agentti käyttää edelleen `0 €` `OfflineAgentLlmClient`-sovitinta; `SearchDocsTool` on testattu yksinään `FakeRagRetriever`:illä ja suora RAG-vastausputki sekä `FakeRagAnswerGenerator`:illä että oikealla `gemini-3.5-flash-lite`-mallilla.)*

### 3. React-käyttöliittymä kotikokkioppaiden kyselyyn (`frontend/`)
- **RED → GREEN:** Luotiin [ragApi.ts](../frontend/src/api/ragApi.ts) (`POST /api/rag/ask`), [KitchenGuideSection.tsx](../frontend/src/components/KitchenGuideSection.tsx) (`Kysy kotikokkioppaista`: 3 esimerkkikysymysnappia, syötevalidointi, lataustila, vastauskortti `[1]`-viitteineen ja `Viitattu`-korostuksineen, ei vastausta -tila sekä virhetila `role="alert"`) ja 4 testiä tiedostoon [KitchenGuideSection.test.tsx](../frontend/src/components/KitchenGuideSection.test.tsx), kytkettiin komponentti tiedostoon [App.tsx](../frontend/src/App.tsx) ja lisättiin tyylit tiedostoon [index.css](../frontend/src/index.css).
- **Varmistus (`frontend/`):**
  - `npm test` → **17/17 läpäisty** (6 testitiedostoa, ml. 4 uutta testiä ja `App.test.tsx`).
  - `npm run build` (`tsc -b && vite build`) → Onnistui.
  - Käyttäjän selainkokeilu (`http://localhost:5173/`): käyttäjä kokeili uutta *Kysy kotikokkioppaista* -näkymää selaimessa ja vahvisti sen toimivan.

---

## 2026-12-21 — `F5`: Elinkaari, käyttöoikeusrajaus ja arviointityökalu (`rag / permission-tests`, `AC-14`, `AC-15`)

### 1. TDD-kierros (`0 €` valesovittimilla ja erillisillä `Path.GetTempPath()`-testi-indekseillä)
- **RED:** Lisättiin `RagIndexStatus` ([RagModels.cs](../backend/Rag/RagModels.cs)), `MaxChars`/`OverlapChars`-parametrit sekä tynkä `GetIndexStatus()` ([SqliteVectorStore.cs](../backend/Rag/SqliteVectorStore.cs)), `requiredReader`-parametri (`AskAsync`, ei vielä välitetty eteenpäin [RagAnswerService.cs](../backend/Rag/RagAnswerService.cs):ssä), tynkä [RagEvaluationService.cs](../backend/Rag/RagEvaluationService.cs) ja 6 uutta testiä tiedostoon [RagLifecycleAndEvalTests.cs](../backend.Tests/RagLifecycleAndEvalTests.cs) → `dotnet test backend.Tests/ArjenRuokaApuri.Tests.csproj --no-restore` epäonnistui odotetusti (`80 passed, 5 failed` — mm. luvattoman `"reseptisalaisuus"`-katkelman vuoto promptiin, pilkkoja-asetusten muutoksen huomiotta jättäminen sekä `NotImplementedException`).
- **GREEN:** Toteutettiin:
  - `max_chars`-, `overlap_chars`- ja ajotilametadata (`last_index_status`, `last_index_error`, `last_indexed_at_utc`) + `GetIndexStatus()` tiedostoon [SqliteVectorStore.cs](../backend/Rag/SqliteVectorStore.cs) (vanha `800/200`-indeksi päivittyy rikkoontumatta).
  - Embedding-kutsu siirrettiin ennen vanhojen dokumenttien poistoa ja epäonnistunut indeksointi kirjataan tilaan `"failed"` ([RagRetrievalService.cs](../backend/Rag/RagRetrievalService.cs)).
  - `requiredReader` välitetään `RagAnswerService.AskAsync` → `IRagRetriever.SearchAsync` -kutsuun ennen promptin rakennusta.
  - [RagEvaluationService.cs](../backend/Rag/RagEvaluationService.cs) (`hit@k`, `recall@k` vain vastattaville `Q1`–`Q3`, vastaamattomat `Q4`–`Q5` erikseen) + CLI-komento `rag eval` tiedostossa [RagCliRunner.cs](../backend/Rag/RagCliRunner.cs).
  - `dotnet build backend/ArjenRuokaApuri.Api.csproj --no-restore` → Onnistui (`0 Warning(s), 0 Error(s)`).
  - `dotnet test backend.Tests/ArjenRuokaApuri.Tests.csproj --no-restore` → **85/85 läpäisty**.
- **Rehellinen erottelu:** Valesovittimen testitulokset (`3/3`, `4/4`, `2/2`) todentavat vain arviointilogiikan, elinkaaren, virhetilan ja käyttöoikeussuodatuksen — **eivät** oikean `gemini-embedding-2-preview`-haun `hit@k`-lukuja. Oikea Free Tier `rag eval` -mittausajo odottaa käyttäjän lupaa.

### 2. Hyväksytty Free Tier `rag eval` -mittaus (`Q1`–`Q5`)
- **Komento:** `dotnet run --project backend/ArjenRuokaApuri.Api.csproj --no-build -- rag eval --index-dir backend/Data/rag-index --top-k 4 --min-score 0.65` (`gemini-embedding-2-preview` + `gemini-3.5-flash-lite`).
- **Tulos:**
  - **`hit@4`: `3/3`** (`Q1`: `1/1`, `0.8607`; `Q2`: `1/1`, `0.8424`; `Q3`: `2/2`, `0.8214`)
  - **`recall@4`: `4/4`**
  - **Vastaamattomat (`Q4`–`Q5`, erikseen):** **`2/2`** (`Q4`: `0` osumaa yli `0.65` → kieltäytyi; `Q5`: `2` osumaa yli `0.65`, `top=0.7323` → kieltäytyi)
- Päivitetty tiedostoon [corpus.md](./corpus.md) (§5).

### 3. Koko `F5`-ominaisuuden katselmointi (`review-and-audit`, `AC-12`–`AC-15`)

| AC | Toteutuskohta | Todellinen havainto | Tila |
| --- | --- | --- | --- |
| **AC-12** | [MarkdownChunker.cs](../backend/Rag/MarkdownChunker.cs), [SqliteVectorStore.cs](../backend/Rag/SqliteVectorStore.cs), [RagRetrievalService.cs](../backend/Rag/RagRetrievalService.cs) | `RagRetrievalTests` (8/8 valesovittimella) + oikea `Q1`–`Q5`-hakukoe (`gemini-embedding-2-preview`): lähde, otsikkopolku, `ChunkId`, `score` ja alkuperäinen teksti palautuvat; valittava indeksihakemisto toimii. | `läpäisty` |
| **AC-13** | [IRagAnswerGenerator.cs](../backend/Rag/IRagAnswerGenerator.cs), [RagAnswerService.cs](../backend/Rag/RagAnswerService.cs), [RagEndpoints.cs](../backend/Endpoints/RagEndpoints.cs), [SearchDocsTool.cs](../backend/Agent/Tools/SearchDocsTool.cs), [KitchenGuideSection.tsx](../frontend/src/components/KitchenGuideSection.tsx) | `RagGroundedAnswerTests` (9/9 valesovittimella) + `KitchenGuideSection.test.tsx` (4/4 Vitest) + oikea `Q1`–`Q5`-vastauskoe (`gemini-3.5-flash-lite`) + käyttäjän selainkokeilu ok. *(Avoimeksi jäi `MealAssistantAgent + search_docs` oikealla agentti-LLM:llä.)* | `läpäisty` *(suora polku; agentti-LLM erikseen avoinna)* |
| **AC-14** | [RagEvaluationService.cs](../backend/Rag/RagEvaluationService.cs), [corpus.md](./corpus.md) | Virallinen `rag eval` (`hit@4 = 3/3`, `recall@4 = 4/4`, `Q4`–`Q5 = 2/2` erikseen) kirjattu tiedostoon `docs/corpus.md`. | `läpäisty` |
| **AC-15** | [SqliteVectorStore.cs](../backend/Rag/SqliteVectorStore.cs), [RagRetrievalService.cs](../backend/Rag/RagRetrievalService.cs), [RagLifecycleAndEvalTests.cs](../backend.Tests/RagLifecycleAndEvalTests.cs) | Erillisellä testi-indeksillä (6/6 uutta testiä, `85/85` xUnit): muutos päivittyy, poistettu ei palaudu, pilkkoja-asetusmuutos nollaa indeksin, epäonnistunut indeksointi kirjautuu tilaan `"failed"` ilman puolitilaa ja `requiredReader` estää luvattoman katkelman pääsyn promptiin. Todellinen rajaus kirjattu `ADR-010`:een. | `läpäisty` |

- **Virheluokittelu (haku vs. generointi vs. aineisto vs. puuttuva tarkistus):**
  - *Haku:* `Q1`–`Q3` osuivat `100 %` (`hit@4 = 3/3`, `recall@4 = 4/4`); `Q4` jäi kynnyksen `0.65` alle (`0` osumaa).
  - *Generointi:* `gemini-3.5-flash-lite` vastasi sanatarkasti viittein `[1]`–`[2]` ja kieltäytyi `Q5`:ssä kahdesta osuvasta katkelmasta huolimatta (`gemini-3.8-flash` aikakatkesi `120 s` kohdalla — vaihdettu `ADR-009`).
  - *Aineisto:* kaikki 3 opasta ovat kuvitteellista harjoitusaineistoa; yksityisiä yhteiskäyttöaineistoja ei indeksoida ilman tunnistautumista.
  - *Puuttuva tarkistus:* `MealAssistantAgent + search_docs` yhteiskäyttöä oikealla agentti-LLM:llä ei ole ajettu (`F4` käyttää `0 €` offline-sovitinta).
- **Siirto `Evals`- ja `Harden`-moduuleihin:** Kirjattu tiedostoon [decisions.md](./decisions.md) (`ADR-010`) ja päivitetty päämäärittelyyn [spec.md](./spec.md).


---

## 2026-12-21 — Erillinen brownfield-työnäyte: Suroi (`brownfield / map`–`cold-review`)

Tämä on erillinen oppimisportfolion työnäyte vieraasta koodikannasta — **Suroin määrittelyä ei kopioida Arjen ruoka-apurin ominaisuudeksi**.

- **Paikallinen kansio:** `c:\Users\sotil\Documents\suroi`
- **Alkuperäinen repo ja tarkka revisio:** `https://github.com/pasilastbot/suroi` (`master` / `333df720711724eef00eda9f466f320ab6d77373`)
- **Keskeiset tuotokset (vain dokumentaatio ja speksi — pelin koodia ei muutettu):**
  - Dokumentointisuunnitelma ja kattavuusraportti: `c:\Users\sotil\Documents\suroi\docs\content-plan.md` (`23` T1–T3-dokumenttia, `219` linkkiä / `0` rikkinäistä, `131` lähdepolkua / `0` puuttuvaa)
  - Ominaisuusmäärittely (*player-character-selection*): `c:\Users\sotil\Documents\suroi\specs\features\player-character-selection.md`
  - Työnäytteen oma katselmointi- ja päätösloki: `c:\Users\sotil\Documents\suroi\docs\learning-log.md`
- **Riippumaton katselmointi (`brownfield / cold-review`):** Toteutettiin tuoreella, lukuoikeudella toimineella `research`-aliagentilla (`77d81742-04a5-46e3-a73b-aa10a248edbd`) ilman kirjoittajan keskustelutaustaa. Korjattiin lähteillä varmennetut virheet (`E-1`–`E-4`, `M-1`–`M-5`, `docs/protocol.md` `D-1`) ja jätettiin 8 tuotepäätöstä (`OD-1`–`OD-8`) omistajalle.
- **Varmennuksen rajaus:** Vain staattinen koodi-, linkki- ja polkutarkistus; pelitestejä tai buildeja ei ajettu. Säilytetty mahdolliseen RDD-jatkoon.

---

## 2026-12-30 — Moduuli 7: Uhkamalli ja paikallinen salaisuustarkistus (`harden / threat-model`)

- **Kohde ja rajaus ([decisions.md](./decisions.md), `ADR-011`):** Oma sovellus Arjen ruoka-apuri (`c:\Users\sotil\Documents\arjen-ruoka-apuri`), paikallinen 2 hengen kotitaloussovellus ilman käyttäjätilejä tai kirjautumista (ei keksittyjä komponentteja).
- **Uhkamalli ([threat-model.md](./threat-model.md)):** Kuvattu todelliset tietovirrat (`Selain ↔ .NET API ↔ SQLite / RAG / OfflineAgentLlmClient → Gemini API`), luottamusrajat, suojattavat tiedot ja vaikutuksen mukaan järjestetty OWASP-uhkataulukko (`T1`–`T7`). Keskeiset näkyvät puutteet siirretty seuraaviin askeliin:
  - `T3`: `POST /api/rag/ask` ja `SearchDocsTool` jättävät `requiredReader`-parametrin `null`:ksi *(Askel 2 `authorization`)*.
  - `T2` / `T5`: epäsuora prompt-injektio, vihamielinen valemalli agenttityökaluille ja operaattorikohtainen kulutuskatto *(Askel 3 `injection`)*.
  - `T4`: peruuttamattoman toiminnon hyväksyntävirta kuvitteellisella testitoiminnolla *(Askel 4 `approval`)*.
- **Peitetty salaisuustarkistus (omistajan ajama PowerShell-tarkistus, ei `gitleaks`:ia koneella):**
  - Tarkistettu: `git ls-files`, `main`-haaran `12` committia (`git log --all -p`) ja `frontend/dist`.
  - Havainto: `2` vaaratonta paikkamerkkiosumaa mallipohjassa `.env.example` / commit `2378079` (`your-gemini-api-key-here`); **`0` oikeaa avainta** — avaimen vaihtoa ei tarvita.
  - Rajaus: ei kata ulkoisia pilvipalveluja tai tulevia `frontend/dist`-koonnoksia ilman uutta tarkistusta.
- **Hyväksytty `.gitignore`-korjaus:** Lisätty `.env.*`, `!.env.example`, `*.pem` ja `*.key` tiedostoon [.gitignore](../.gitignore) ja varmennettu `git check-ignore`-komennolla.
- **Lisätarkistus (`gitleaks`):** Omistaja asensi `gitleaks`-työkalun ja ajoi `gitleaks detect --redact --no-banner` (`2026-12-30`) → **`no leaks found`**.

---

## 2026-12-30 — Moduuli 7: Paikalliset tietorajat ja `DefaultReader`-pakotus (`harden / authorization`)

- **Päätös ([decisions.md](./decisions.md), `ADR-012`):** Ei keksittyä kirjautumista paikalliseen 2 hengen sovellukseen; korjattiin todellinen `T3`-aukko pakottamalla palvelinpuolen `RagOptions.DefaultReader` (`"Paikalliset käyttäjät (2 hengen kotitalous)"`) sekä reitillä `POST /api/rag/ask` ([RagEndpoints.cs](../backend/Endpoints/RagEndpoints.cs)) että työkalussa [SearchDocsTool.cs](../backend/Agent/Tools/SearchDocsTool.cs).
- **TDD (RED → GREEN, [AuthorizationBoundaryTests.cs](../backend.Tests/AuthorizationBoundaryTests.cs)):**
  - RED: `dotnet test --no-restore --filter AuthorizationBoundaryTests` → `2` epäonnistui, `2` läpäisi (`ZEBRA-999` vuoti `SearchDocsTool`:sta ja `POST /api/rag/ask` palautti `grounded=True`).
  - GREEN: lisättiin `RagOptions.DefaultReader` ja palvelinpuolen välitys → `dotnet build --no-restore` (`0 Warning(s), 0 Error(s)`), `dotnet test --no-restore` → **`101/101` läpäisty** *(ensimmäinen koko paketin ajo nappasi kysymyksen kaiun koko JSON-rungossa; testi tarkennettiin tarkistamaan `answer`- ja `sources`-kentät)*.
- **Eristetty negatiivisen testin tarkistuskoe (tilapäinen `git worktree`, `env_exists=False`, `db_files=0`):**
  - `requiredReader: null` → `NEG_EXIT_CODE=1` (`2` epäonnistui, `2` läpäisi: `ZEBRA-999` vuoti molemmissa kieltävissä testeissä).
  - `DefaultReader` palautettu (`--no-incremental`) → `POS_EXIT_CODE=0` (**`4/4` läpäisty**).
  - Worktree poistettu siististi (`git worktree list` näyttää vain päärepon).

---

## 2026-12-30 — Moduuli 7: Prompt injection, työkalurajat ja kulutuskatot (`harden / injection`)

- **Toteutetut lisärajat:**
  - [OperatorDailyQuota.cs](../backend/Services/OperatorDailyQuota.cs): säieturvallinen UTC-päiväkohtainen muistilaskuri (`100` RAG / `100` agentti) kytketty tiedostoihin [Program.cs](../backend/Program.cs), [RagEndpoints.cs](../backend/Endpoints/RagEndpoints.cs) ja [AgentEndpoints.cs](../backend/Endpoints/AgentEndpoints.cs) (`429 Too Many Requests` ennen mallikutsua).
  - [MealAssistantAgent.cs](../backend/Agent/MealAssistantAgent.cs): `BuildSystemPrompt()` merkitsee `SavedMeals`-muistiinpanot ja `search_docs`-katkelmat epäluotetuksi dataksi.
- **TDD (RED → GREEN, [PromptInjectionSecurityTests.cs](../backend.Tests/PromptInjectionSecurityTests.cs)):**
  - RED: `dotnet test --no-restore --filter PromptInjectionSecurityTests` → käännösvirhe (`OperatorQuotaOptions` / `IOperatorDailyQuota` puuttuivat).
  - GREEN: `dotnet build --no-restore` (`0 Warning(s), 0 Error(s)`), `dotnet test --no-restore` → **`106/106` läpäisty** *(ensimmäinen koko ajo osoitti, että sallitussa testidokumentissa ollut sana `ZEBRA-999` sai sen osumaan omaan hakuunsa; sallitun dokumentin injektioteksti muutettiin viittaamaan rajoitettuun oppaaseen ilman salaista koodia, jotta `admin-only`-suodatus todentui puhtaasti)*.
- **Erottelu ja jäljelle jäävät riskit:** 5 uutta testiä ajettiin vihamielisellä **valemallilla** (`0 €`), eivätkä ne korvaa oikeaa malliajoa (`rag-adv-01` `2/2` on aiempi oikea RAG-mittaus; agentti on yhä offline-tilassa). Päiväkohtainen muistilaskuri nollautuu uudelleenkäynnistyksessä, ja sallitun datan sisällön toistaminen vastauksessa jää osin järjestelmäohjeen varaan.

---

## 2026-12-30 — Moduuli 7: Ihmisen hyväksyntä peruuttamattomille toimille (`harden / approval`)

- **Toteutus (vain kuvitteellisella testidatalla, ei oikeita viestejä/maksuja/oikean datan poistoa):**
  - [PendingAction.cs](../backend/Models/PendingAction.cs), [PendingActionService.cs](../backend/Services/PendingActionService.cs), [PendingActionEndpoints.cs](../backend/Endpoints/PendingActionEndpoints.cs), [AppDbContext.cs](../backend/Data/AppDbContext.cs), [DatabaseInitializer.cs](../backend/Data/DatabaseInitializer.cs) (`PRAGMA journal_mode=WAL` + `CREATE TABLE IF NOT EXISTS PendingActions`) ja [Program.cs](../backend/Program.cs).
  - Paikallinen `delete_saved_meal`: SHA-256 `ContentHash`, `ExpiresAtUtc` (`15 min`), `IdempotencyKey` ja atominen SQLite-lunastus (`IsolationLevel.Serializable` + ehdollinen `UPDATE ... WHERE Status = 'pending' AND ContentHash = $expectedHash AND ExpiresAtUtc > $nowText` samassa transaktiossa poiston kanssa).
  - Ulkoinen testisovitin (`InMemoryMockExternalActionAdapter`): kaksi erillistä transaktiota (`pending → executing` → ulkoinen kutsu transaktion ulkopuolella → `completed`) sekä `reconcile`-selvitys epäselvän tuloksen varalle.
- **TDD (RED → GREEN, [PendingActionApprovalTests.cs](../backend.Tests/PendingActionApprovalTests.cs)):**
  - RED: käännösvirhe (`IExternalActionAdapter`, `IPendingActionTestHook` puuttuivat).
  - GREEN: `dotnet build --no-restore` (`0 Warning(s), 0 Error(s)`), `dotnet test --no-restore` → **`112/112` läpäisty** (hylkäys, vanheneminen, muuttunut sisältö/väärä hash, rinnakkainen `Task.WhenAll`-kaksoishyväksyntä, katkos ulkoisen kutsun ja tilakirjauksen välissä + `reconcile`, E2E-virta tallennetun tilan tarkistuksineen).
- **Avoimet riskit:** Oikean ulkoisen palvelun uusintarajoja ei ole testattu (vain muistisovitin), `v1` `DELETE /api/meals/{id}` on säilytetty yhteensopivuuden vuoksi ja monikäyttäjätilassa hyväksyjäoikeus vaatii istuntotunnistuksen (`ADR-012`).
