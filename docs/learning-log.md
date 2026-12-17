# Oppimis- ja tarkistusloki — Arjen ruoka-apuri

## 2026-12-17 — v1-ominaisuuksien `F1`–`F3` TDD-toteutus (`greenfield / test-first`)

### 1. Yhteenveto TDD-sykleistä (RED → GREEN)

1. **`F1` — Raaka-ainehaku (`AC-1`, `AC-2`, `AC-3`):**
   - **RED 1 (palvelukerros):** [RecipeSearchServiceTests.cs](file:///c:/Users/sotil/Documents/AIProjekti/backend.Tests/RecipeSearchServiceTests.cs) (`SearchByIngredients_WithThreeExampleIngredients_RanksBestMatchesFirstAndExcludesNonMatches`) epäonnistui odotetusti (`Expected: 2, Actual: 0`) tynkätoteutuksella.
   - **GREEN 1:** Toteutettiin [RecipeSearchService.cs](file:///c:/Users/sotil/Documents/AIProjekti/backend/Services/RecipeSearchService.cs) (`Trim`, tyhjien/duplikaattien poisto, `Contains` kirjainkoosta riippumatta, järjestys osumien/puuttuvien/hintatason/ajan mukaan) → `3/3` läpäisty.
   - **RED 2 (loput F1-säännöt + API):** Laajennettiin `RecipeSearchServiceTests.cs` ja luotiin [RecipesApiTests.cs](file:///c:/Users/sotil/Documents/AIProjekti/backend.Tests/RecipesApiTests.cs) → `8 passed, 3 failed` (API palautti `404 NotFound`).
   - **GREEN 2:** Luotiin 12 arkireseptin alustusdata ([RecipeSeedData.cs](file:///c:/Users/sotil/Documents/AIProjekti/backend/Data/RecipeSeedData.cs)), [DatabaseInitializer.cs](file:///c:/Users/sotil/Documents/AIProjekti/backend/Data/DatabaseInitializer.cs) ja `POST /api/recipes/search` ([RecipeEndpoints.cs](file:///c:/Users/sotil/Documents/AIProjekti/backend/Endpoints/RecipeEndpoints.cs)) → `11/11` läpäisty.
2. **`F2` & `F3` — Aterian muokkaus ja pysyvä tallennus (`AC-4`, `AC-5`, `AC-6`):**
   - **RED:** Lisättiin [SavedMeal.cs](file:///c:/Users/sotil/Documents/AIProjekti/backend/Models/SavedMeal.cs), [ISavedMealService.cs](file:///c:/Users/sotil/Documents/AIProjekti/backend/Services/ISavedMealService.cs), tynkä `SavedMealService`, [SavedMealEndpoints.cs](file:///c:/Users/sotil/Documents/AIProjekti/backend/Endpoints/SavedMealEndpoints.cs) sekä testit [SavedMealServiceTests.cs](file:///c:/Users/sotil/Documents/AIProjekti/backend.Tests/SavedMealServiceTests.cs) ja [SavedMealsApiTests.cs](file:///c:/Users/sotil/Documents/AIProjekti/backend.Tests/SavedMealsApiTests.cs) → `11 passed, 10 failed`.
   - **GREEN:** Toteutettiin [SavedMealService.cs](file:///c:/Users/sotil/Documents/AIProjekti/backend/Services/SavedMealService.cs) (validointi, JSON-aineslista, `SourceRecipeId`-viitteen tarkistus ilman pohjareseptin muuttamista, SQLite-CRUD ja `UpdatedAt`-järjestys) → `21/21` läpäisty.
3. **Frontend (`F1`–`F3`, React + Vitest):**
   - **RED:** Kirjoitettiin [recipesApi.test.ts](file:///c:/Users/sotil/Documents/AIProjekti/frontend/src/api/recipesApi.test.ts), [RecipeSearchSection.test.tsx](file:///c:/Users/sotil/Documents/AIProjekti/frontend/src/components/RecipeSearchSection.test.tsx) ja laajennettiin [App.test.tsx](file:///c:/Users/sotil/Documents/AIProjekti/frontend/src/App.test.tsx) tynkien päälle → `2 passed, 6 failed`.
   - **GREEN:** Toteutettiin [recipesApi.ts](file:///c:/Users/sotil/Documents/AIProjekti/frontend/src/api/recipesApi.ts), [mealsApi.ts](file:///c:/Users/sotil/Documents/AIProjekti/frontend/src/api/mealsApi.ts), [RecipeSearchSection.tsx](file:///c:/Users/sotil/Documents/AIProjekti/frontend/src/components/RecipeSearchSection.tsx), [MealEditor.tsx](file:///c:/Users/sotil/Documents/AIProjekti/frontend/src/components/MealEditor.tsx), [SavedMealsSection.tsx](file:///c:/Users/sotil/Documents/AIProjekti/frontend/src/components/SavedMealsSection.tsx) ja [App.tsx](file:///c:/Users/sotil/Documents/AIProjekti/frontend/src/App.tsx) → `8/8` läpäisty ja `npm run build` onnistui.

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

1. Käyttäjä kirjoittaa hakukenttään `kana, pasta, kerma` komponentissa [RecipeSearchSection.tsx](file:///c:/Users/sotil/Documents/AIProjekti/frontend/src/components/RecipeSearchSection.tsx) ja painaa *Hae reseptejä*.
2. `parseIngredientsInput` ja `searchRecipes` tiedostossa [recipesApi.ts](file:///c:/Users/sotil/Documents/AIProjekti/frontend/src/api/recipesApi.ts) pilkkovat syötteen listaksi `["kana", "pasta", "kerma"]` ja lähettävät `POST /api/recipes/search`.
3. Kehitystilassa [vite.config.ts](file:///c:/Users/sotil/Documents/AIProjekti/frontend/vite.config.ts) ohjaa `/api`-pyynnön osoitteeseen `http://localhost:5080`.
4. [RecipeEndpoints.cs](file:///c:/Users/sotil/Documents/AIProjekti/backend/Endpoints/RecipeEndpoints.cs) vastaanottaa pyynnön ja kutsuu HTTP-riippumatonta palvelua [RecipeSearchService.cs](file:///c:/Users/sotil/Documents/AIProjekti/backend/Services/RecipeSearchService.cs) (`SearchByIngredientsAsync`).
5. Palvelu lukee reseptit ja raaka-aineet EF Corella ([AppDbContext.cs](file:///c:/Users/sotil/Documents/AIProjekti/backend/Data/AppDbContext.cs)) paikallisesta SQLite-tietokannasta, laskee osumat ja puuttuvat ainekset sekä järjestää tulokset.
6. JSON-vastaus palaa `RecipeSearchSection`-komponentille, joka näyttää reseptikortit osumasuhteineen (`3/4`) ja puuttuvine aineksineen (`sipuli`).

---

### 5. Mitä testit eivät tarkista (avoinna katselmointivaiheeseen)

- **Visuaalinen asettelu ja mobiilileveys selaimessa:** Vitest (`jsdom`) ei laske oikeaa CSS-asettelua eikä testaa näkymää kapealla puhelinnäytöllä.
- **Täysi end-to-end-selainpolku uudella UI:lla:** Rungon selainyhteys varmistettiin aiemmin, mutta `F1`–`F3`-näkymien yhteistoimintaa oikeassa selaimessa (haku → muokkaus → tallennus → sivupäivitys → backendin uudelleenkäynnistys → päivitys/poisto) ei ole vielä ajettu selaimessa.
- **Hakulogiikan osumahuomio:** Yksinkertainen alimerkkijono-osuma (`Contains`) tarkoittaa, että esim. `"kana"` osuu sekä `"kanasuikaleet"` että sanoihin `"kananmuna"` ja `"porkkana"` (havaittu live-savutestissä; `"Kermainen kanapasta"` pysyy silti 3/4-osumalla ykkösenä).
- **NuGet-palautus käyttäjän terminaalissa:** Agentin testiajot käyttivät `--no-restore`-valitsinta sandboxin `NuGet.Config`-rajoituksen vuoksi; täysi `dotnet test` ilman `--no-restore` ajetaan käyttäjän omassa terminaalissa.
