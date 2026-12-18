# AGENTS.md — Arjen ruoka-apuri

Tämä tiedosto sisältää projektin yhteiset työohjeet koodausagentille. Antigravity lataa juuren `AGENTS.md`-tiedoston automaattisesti kansiopohjaisena sääntönä kaikissa tämän projektin keskusteluissa; tarvittaessa käyttäjä voi myös pyytää agenttia lukemaan sen suoraan nimeltä.

---

## 1. Projektin tavoite ja arkkitehtuuri

**Arjen ruoka-apuri** auttaa kiireistä kotikokkia keksimään edullisia arkiruokia kaapista löytyvistä raaka-aineista, muokkaamaan ehdotuksia ja tallentamaan omat ateriansa paikalliseen tietokantaan.

Projektin rakenne (`F1`–`F3` toteutettu testivetoisesti ja katselmoitu `v1`-tasolle):
- `frontend/` — React + TypeScript + Vite (testit: Vitest + Testing Library; proxy `/api` → `http://localhost:5080`; komponentit `RecipeSearchSection`, `MealEditor`, `SavedMealsSection`)
- `backend/` — ASP.NET Core Web API (.NET 10 LTS)
  - `Endpoints/` — HTTP-reitit ja perusvalidointi (`HealthEndpoints.cs`, `RecipeEndpoints.cs`, `SavedMealEndpoints.cs`, `AgentEndpoints.cs`)
  - `Services/` — **HTTP-riippumaton palvelukerros** (ei riippuvuutta `HttpContext`iin tai HTTP-statuskoodeihin; kutsutaan myös myöhemmästä Moduuli 2:n AI-agentista; `IHealthService`, `IRecipeSearchService`, `ISavedMealService`)
  - `Agent/` — Moduuli 2:n agenttisilmukka, runtime-Skill-lataaja ja `0 €` offline-sovitin (`MealAssistantAgent.cs`, `OfflineAgentLlmClient.cs`, `IAgentLlmClient.cs`, `AgentModels.cs`, `Agent/Skills/AgentSkillLoader.cs`, `Agent/Skills/*.md`) ja lukevat työkalukääreet `Agent/Tools/` (`IAgentTool.cs`, `SearchRecipesTool.cs`, `ListSavedMealsTool.cs`)
  - `Data/` — Entity Framework Core + paikallinen SQLite-tietokanta (`AppDbContext.cs`, `DatabaseInitializer.cs`, `RecipeSeedData.cs`)
  - `Models/` — Tietomallit (`Recipe.cs`, `SavedMeal.cs`)
- `backend.Tests/` — xUnit-testiprojekti (`HealthSmokeTests.cs`, `RecipeSearchServiceTests.cs`, `RecipesApiTests.cs`, `SavedMealServiceTests.cs`, `SavedMealsApiTests.cs`, `SearchRecipesToolTests.cs`, `ListSavedMealsToolTests.cs`, `MealAssistantAgentTests.cs`, `AgentApiTests.cs`, `AgentSkillLoaderTests.cs`)

---

## 2. Määrittely- ja dokumentaatiorakenne

- [docs/brief.md](docs/brief.md) — Alkuperäinen projektikuvaus (ei muuteta ilman käyttäjän pyyntöä).
- [docs/spec.md](docs/spec.md) — Sovelluksen päämäärittely, yleiskuva, vaiheiden rajat ja linkkihakemisto.
- [docs/features/README.md](docs/features/README.md) — Ominaisuushakemisto ja kaikkien projektin `AC`-tunnisteiden yhteenveto.
- `docs/features/<id>/spec.md` — Ominaisuuskohtaiset määrittelyt, UI-tilat, rajapinnat ja hyväksymiskriteerit.
- `docs/learning-log.md` — Oppimis- ja tarkistusloki (luodaan toteutus- ja katselmointivaiheessa; säilytetään aina aiemmat merkinnät).

---

## 3. Työtapa ja hyväksyntärajat

1. **Lue määrittely ennen koodia:** Tarkista aina ensin `docs/spec.md` ja kyseisen ominaisuuden `docs/features/<id>/spec.md`.
2. **Hyväksytty ominaisuus toteutetaan testivetoisesti (TDD):** Kun käyttäjä on hyväksynyt ominaisuusmäärittelyn, sen saa toteuttaa TDD-kierroksella (RED → GREEN → REFACTOR) ilman, että jokainen yksittäinen testi hyväksytetään erikseen.
3. **Rajauksen muutos vaatii uuden päätöksen:** Jos jokin hyväksymiskriteeri (`AC-*`), tietomalli, rajapinta tai vaiherajaus muuttuu, pysähdy ja pyydä käyttäjän hyväksyntä ennen toteutusta.
4. **v1-rajaukset (älä toteuta ilman erillistä päätöstä):**
   - Ei ostoksia, ostoslistoja tai kauppakohtaisia hintoja.
   - Ei ravitsemusneuvontaa (kalorit, makrot, terveysväittämät) eikä allergiaturvallisuuden lupausta.
   - Ei AI-/LLM-kutsuja, RAG-hakua, käyttäjätilejä/kirjautumista tai pilvijulkaisua (Azure) vielä v1:ssä.
5. **Rehellinen raportointi:** Älä väitä rakentamatonta toimintoa toimivaksi tai ajamatonta komentoa testatuksi. Erota agentin ajamat testit ja käyttäjän selainhavainnot sekä tarkistamatta jääneet asiat.

---

## 4. Projektin Skillit ja niiden käyttötapa

Skillit sijaitsevat Antigravityn tukemassa projektikohtaisessa polussa `.agents/skills/<nimi>/SKILL.md`. Antigravity tunnistaa Skillien nimet ja kuvaukset automaattisesti myös uudessa istunnossa.

Voit käynnistää Skillin uudessa istunnossa mainitsemalla sen nimeltä (esim. *"Käytä `spec-driven-development`- ja `test-driven-development`-Skillejä ominaisuuteen F1"*):

1. **`spec-driven-development`** (`.agents/skills/spec-driven-development/SKILL.md`)
   - Ylläpitää `docs/spec.md`-yleiskuvaa, `docs/features/README.md`-hakemistoa, ominaisuuskohtaisia määrittelyjä (`docs/features/<id>/spec.md`) sekä yksilöllisiä `AC`-tunnisteita.
2. **`test-driven-development`** (`.agents/skills/test-driven-development/SKILL.md`)
   - Ohjaa RED → GREEN → REFACTOR -sykliä: vaatii aidon puuttuvasta toiminnosta johtuvan testivirheen ennen toteutusta ja kieltää testien heikentämisen.
3. **`review-and-audit`** (`.agents/skills/review-and-audit/SKILL.md`)
   - Katselmoi jokaisen ominaisuuden `AC`-kriteereittäin todellisen näytön perusteella ja tarkistaa arkkitehtuuri-, tietoturva-, tietojenkäsittely- ja UI/UX-asiat.

---

## 5. Komennot (tarkistetut vs. tarkistamattomat)

### Agentin tarkistamat komennot
- Backend-build: `dotnet build backend/ArjenRuokaApuri.Api.csproj --no-restore` *(0 virhettä, 0 varoitusta; `--no-restore` vältää sandboxissa `NuGet.Config`-lukuongelman)*
- Backend-testit: `dotnet test backend.Tests/ArjenRuokaApuri.Tests.csproj --no-restore` *(62/62 läpäisty)*
- Backend-käynnistys (savutesti): `dotnet run --project backend/ArjenRuokaApuri.Api.csproj --no-build --urls http://localhost:5080` *(vastaa `GET /api/health`, `POST /api/recipes/search`, `GET /api/meals` → `200 OK`)*
- Frontend-testit (kansiossa `frontend/`): `npm test` *(Vitest: 13/13 läpäisty)*
- Frontend-build (kansiossa `frontend/`): `npm run build` *(`tsc -b && vite build` onnistui)*
- Frontend-kehityspalvelin (kansiossa `frontend/`, runkosavutesti): `npx vite --port 5173 --strictPort` *(vastaa `GET http://localhost:5173/` → `200 OK`)*

### Käyttäjän omassa terminaalissa ja selaimessa tarkistamat komennot
- Backend-käynnistys (projektin juuresta): `dotnet run --project backend/ArjenRuokaApuri.Api.csproj`
- Backend-testit ilman `--no-restore`-valitsinta: `dotnet test backend.Tests/ArjenRuokaApuri.Tests.csproj` *(kaikki läpäisty)*
- Frontend-käynnistys (kansiossa `frontend/`): `npm run dev`
- Selainkokeilu (`http://localhost:5173/`): näytti `Tila: ok — SQLite: yhdistetty`, Viten `/api`-proxy → .NET API → SQLite varmistettu, hakupolku + muokkaus + tallennus + päivitys (ml. `Päivitetty:`-aikaleima korteissa) + poisto ja pysyvyys uudelleenkäynnistyksen yli toimivat.

### Vielä tarkistamattomat komennot
- **`[TARKISTAMATON]`** Erillinen `dotnet build backend/ArjenRuokaApuri.Api.csproj` ilman `--no-restore`-valitsinta (palautus ja käännös tulivat kuitenkin varmistettua käyttäjän `dotnet test` -ajon yhteydessä).
