# Arjen ruoka-apuri — Uhkamalli ja salaisuustarkistus (`harden / threat-model`)

## 1. Kohde, käyttömalli ja todelliset komponentit

- **Kohde:** `c:\Users\sotil\Documents\arjen-ruoka-apuri` (`main`-haara, `12` committia).
- **Käyttömalli:** **Paikallinen 2 hengen kotitaloussovellus** ilman käyttäjätilejä, kirjautumista tai pilvijulkaisua (`ADR-006`, `ADR-010`, `ADR-011`).
- **Todelliset AI- ja RAG-komponentit:**
  - **`F4` Agentti:** `POST /api/agent/chat` → `MealAssistantAgent` ([MealAssistantAgent.cs](../backend/Agent/MealAssistantAgent.cs)), runtime-Skill [pantry-meal-suggestion.md](../backend/Agent/Skills/pantry-meal-suggestion.md), kolme **vain lukevaa** työkalua (`search_recipes`, `list_saved_meals`, `search_docs`) ja ajonaikainen **`0 €` `OfflineAgentLlmClient`** (ei ulkoista LLM-kutsua).
  - **`F5` RAG:** `POST /api/rag/ask` sekä CLI `rag chunks|index|search|ask|eval|eval-run|eval-judge` → `RagAnswerService` + `ConfiguredRagRetriever` / `RagRetrievalService` + `SqliteVectorStore` (`backend/Data/rag-index/rag.db`) + `GeminiRagEmbedder` (`gemini-embedding-2-preview`) + `GeminiRagAnswerGenerator` (`gemini-3.5-flash-lite`); aineistona 3 kuvitteellista harjoitusopasta (`docs/knowledge/*.md`).
- **Mitä sovelluksessa EI ole (ei keksitty uhkamalliin):**
  - Ei käyttäjätilejä, salasanoja tai istuntotunnisteita.
  - Ei tietokantaan kirjoittavia tai poistavia agenttityökaluja.
  - Ei ulkoisia sähköposti-, kalenteri-, maksu- tai julkaisuintegraatioita.

---

## 2. Tietovirrat ja luottamusrajat

```mermaid
flowchart LR
    Browser["Selain (React/Vite :5173)"] -->|"HTTP /api-proxy"| Api["Paikallinen .NET API (:5080)"]
    Api -->|"EF Core (CRUD)"| AppDb["SQLite ruokaapuri.db (Recipes, SavedMeals)"]
    Api -->|"RAG-haku"| RagDb["SQLite rag.db (Chunks, IndexMetadata)"]
    Api --> Agent["MealAssistantAgent (OfflineAgentLlmClient)"]
    Agent -->|"vain luku (JSON-skeema)"| Tools["Työkalut: search_recipes, list_saved_meals, search_docs"]
    Tools --> AppDb
    Tools --> RagDb
    Docs["docs/knowledge/*.md & Skills/*.md"] -->|"indeksointi / prompti"| Api
    Api -->|"HTTPS + x-goog-api-key (kysymys + oppaat)"| Gemini["Ulkoinen Google Gemini API"]
```

| Luottamusraja | Kulkeva tieto | Kuka hallitsee | Keskeinen kysymys |
| --- | --- | --- | --- |
| **Selain → `.NET API` (`:5173` → `:5080`)** | Raaka-ainelistat, ateria-CRUD, chat-viestit (`history`), RAG-kysymykset | Käyttäjä / selain | Onko syöte validoitu? Voiko pyyntö ylittää tietorajan tai poistaa dataa vahingossa? |
| **`.NET API` → SQLite (`ruokaapuri.db`, `rag.db`)** | `Recipes`, `SavedMeals`, `Chunks`, `IndexMetadata` | Paikallinen palvelin | Onko kyselyt parametroituja? Rajataanko `Readers` tietokantatasolla? |
| **`MealAssistantAgent` → Työkalut** | Validoitavat JSON-argumentit (`ingredients`, `limit`, `query`, `topK`) | Kielimalli (tulevaisuudessa) / offline-sovitin | Voiko malli kutsua tuntematonta työkalua tai ylittää sallitut argumenttirajat? |
| **Dokumentti / tallennettu tieto → Prompti** | `docs/knowledge/*.md` (`<lahteet>`), `Skills/*.md`, `SavedMeals`-muistiinpanot | Paikallinen aineisto / käyttäjä | Voiko tekstiin piilotettu käsky ohittaa järjestelmäohjeet? |
| **Palvelin → Google Gemini API** | Kysymys + `AllowExternalEmbedding: true` -merkityt kuvitteelliset oppaat + `x-goog-api-key` | Palvelin (`DotEnvLoader`) → ulkoinen palvelu | Vuotaako API-avain tai käyttäjän omat `SavedMeals`-tiedot ulos? |

---

## 3. Suojattavat tiedot ja resurssit

1. **`GEMINI_API_KEY`** (`.env` / ympäristömuuttuja) — ei saa päätyä Git-historiaan, lokitukseen eikä selaimelle päätyvään `frontend/dist`-koonnokseen.
2. **Paikalliset ateriatiedot (`SavedMeals`)** tiedostossa `backend/Data/ruokaapuri.db` — eivät saa kadota vahingossa eivätkä lähteä ulkoiseen Gemini API:in.
3. **Reseptipohjat (`Recipes`) ja RAG-indeksi (`docs/knowledge/*.md`, `rag.db`)** — eheys ja `Readers`-suodatuksen pitävyys.
4. **Gemini Free Tier -kiintiö ja paikallisen API:n käytettävyys** — ettei silmukka tai pyyntöryöppy kuluta kiintiötä.

---

## 4. Uhkataulukko (järjestetty vaikutuksen mukaan, OWASP LLM Top 10 & Web Top 10)

| ID | Uhka (OWASP) | Luottamusraja | Vaikutus | Nykyinen suojaus | Todellinen testi / tila |
| --- | --- | --- | --- | --- | --- |
| **`T1`** | **Salaisuusvuoto** (OWASP LLM02) — `GEMINI_API_KEY` vuotaa gitiin, `frontend/dist`-koonnokseen tai lokiin | Kehitysympäristö → Git / selain / loki | **Korkea:** luvaton API-käyttö / kiintiön kulutus | `.gitignore` sisältää `.env`, `.env.local`, `.env.*` (`!.env.example`), `*.pem` ja `*.key`; `DotEnvLoader` lukee avaimen vain palvelimella; `x-goog-api-key`-otsake ilman lokitusta; `UseExceptionHandler` ei palauta pinojälkiä | **Paikallinen salaisuustarkistus ajettu (`2026-12-30`):** `0` oikeaa avainta (`2` vaaratonta paikkamerkkiosumaa `.env.example` / `2378079`); `.gitignore` varmennettu `git check-ignore`:lla |
| **`T2`** | **Prompt injection** (OWASP LLM01) — suora ohituskäsky kysymyksessä tai epäsuora käsky oppaassa / `SavedMeals`-muistiinpanossa | Selain → API; dokumentti / `SavedMeals` → prompti | **Korkea:** ohjeiden ohitus, harhaanjohtava vastaus tai luvaton työkalukutsu | `<lahteet>`-dataerottelu (`RagGroundingRules`); `MealAssistantAgent` merkitsee datan epäluotetuksi; vain 3 lukevaa työkalua + `additionalProperties: false` + tuntemattoman työkalun esto (`ExecuteToolAsync`) | **Testattu (`2026-12-30`):** vihamielisen valemallin testit [PromptInjectionSecurityTests.cs](../backend.Tests/PromptInjectionSecurityTests.cs) (`5/5`, koko paketti `106/106`) + suora RAG-injektio oikealla mallilla (`evals`: `rag-adv-01` `2/2`); *agentti yhä `0 €` offline-tilassa* |
| **`T3`** | **Tietoraja ja lukuoikeuden ohitus** (OWASP A01 / LLM02) — rajoitetun `Readers`-luokan katkelma vuotaa `POST /api/rag/ask` -reitillä tai `SearchDocsTool`-työkalussa | Selain → `/api/rag/ask`; agentti → `search_docs` → `SqliteVectorStore` | **Korkea:** väärän käyttöoikeusluokan aineiston vuoto vastaukseen tai promptiin | Palvelinpuolen kiinteä `RagOptions.DefaultReader = "Paikalliset käyttäjät (2 hengen kotitalous)"` pakotettu `RagEndpoints.cs`:ssä ja `SearchDocsTool.cs`:ssä (`ADR-012`); `WHERE Readers = $reader` SQL-suodatus; `SavedMeals`/`Recipes` ovat 2 hengen yhteisiä ilman tilejä | **Testattu ja korjattu (`2026-12-30`):** `AuthorizationBoundaryTests` (`4/4`, koko paketti **`101/101`**) + eristetty worktree-koe (poistettuna `2/4` fail, palautettuna `4/4` pass) |
| **`T4`** | **Excessive Agency / peruuttamaton poisto** (OWASP LLM06) — `DELETE /api/meals/{id}` poistaa aterian heti ilman hyväksyntätilaa tai tuleva kirjoittava agenttityökalu toimii vahingossa | Selain → `DELETE /api/meals/{id}` / `/api/pending-actions` (sekä tulevat muuttavat työkalut) | **Keskitaso–Korkea:** pysyvä tietojen menetys tai toistuva ulkoinen vaikutus | Nykyisellä agentilla **ei** ole kirjoittavia työkaluja; lisätty turvallinen `PendingAction`-hyväksyntämalli (`ContentHash`, `ExpiresAtUtc`, `IdempotencyKey`, atominen SQLite-lunastus, ulkoinen testisovitin transaktion ulkopuolella + `reconcile`) | **Testattu kuvitteellisella datalla (`2026-12-30`):** [PendingActionApprovalTests.cs](../backend.Tests/PendingActionApprovalTests.cs) (`6/6`, koko paketti **`112/112`**); oikean ulkoisen palvelun uusintarajat avoinna |
| **`T5`** | **Rajaton kulutus** (OWASP LLM10) — silmukka tai toistuvat API-pyynnöt kuluttavat Gemini Free Tier -kiintiön | Selain → `/api/rag/ask` ja `/api/agent/chat` → Gemini API | **Keskitaso:** kiintiön loppuminen tai palvelun hidastuminen | Agentin silmukkarajat (`MaxModelTurns=4`, `MaxToolCalls=6`, `Timeout=20 s`); `RagAnswerService` ohittaa generoinnin jos `0` osumaa; `InMemoryOperatorDailyQuota` (`100` RAG / `100` agentti per UTC-päivä → `429 Too Many Requests`); pituusrajat (`500` / `1000`) | **Testattu (`2026-12-30`):** `MealAssistantAgentTests`, `RagGroundedAnswerTests`, `PromptInjectionSecurityTests` (`BurstToolCalls` + `OperatorDailyQuota` `429`) |
| **`T6`** | **Hallusinaatio ja kielletyt väitteet** (OWASP LLM09) — malli keksii hintoja, kaloreita, allergialupauksia tai olemattomia `[n]`-viitteitä | Gemini API → `RagAnswerService` → selain | **Keskitaso:** virheellinen tai rajauksen ylittävä neuvo käyttäjälle | `RagGroundingRules.ValidateCitations`, `grounded`-lippu, `min_score=0.65`, kieltäytymisohje | `RagGroundedAnswerTests`, `evals` (`rag-unans-01`, `rag-adv-01`, `rag-hold-03`, `top_k`-vertailu) |
| **`T7`** | **Luvattoman tiedon lähettäminen mallipalveluun** (OWASP LLM02) — `SavedMeals`-tiedot tai luvattomat tiedostot lähetetään ulkoiseen Gemini API:in | Palvelin → Gemini API | **Matala–Keskitaso:** yksityisen datan vuoto kolmannelle osapuolelle | `F4`-agentti käyttää `OfflineAgentLlmClient`:iä (ei verkkokutsuja); `RagRetrievalService.IndexDocumentsAsync` tarkistaa `AllowExternalEmbedding`-lipun ennen embedding-kutsua | `RagRetrievalTests` (`AllowExternalEmbedding`-esto); `OfflineAgentLlmClient` on paikallinen |

---

## 5. Paikallinen salaisuustarkistus (suunnitelma, rajaus ja tulokset)

- **Menetelmä (`2026-12-30`):** Omistaja ajoi itse omassa terminaalissaan salaisuudet peittävän PowerShell-tarkistuksen (`.env`-tiedostoa, avaintiedostoja tai raakoja osumarivejä **ei** luettu agentin keskusteluun; koneella ei ollut `gitleaks`-komentoa). Tarkistetut kuviot: Google API -avaimet (`AIza...`), `sk-...`, `ghp_...`, yksityisavaimet (`BEGIN ... PRIVATE KEY`) sekä `GEMINI_API_KEY=...`-sijoitukset.
- **Tarkistettu aineisto:**
  1. Kaikki Git-seuratut tiedostot (`git ls-files`)
  2. Käytettävissä oleva Git-historia (`main`-haaran `12` committia, `git log --all -p`)
  3. Selaimelle päätyvä koonti (`frontend/dist/`, olemassa levyllä; uusi `npm run build` edellyttää uutta tarkistusta)
- **Tulokset (peitetyt):**
  - Osumia yhteensä: **`2` kpl**, molemmat vaarattomia vääriä hälytyksiä julkisesta mallipohjasta [.env.example](../.env.example):
    - `[tiedosto] .env.example -> Gemini_env_assign [PEITETTY]` *(paikkamerkki `your-gemini-api-key-here`)*
    - `[git-historia] 2378079 -> Gemini_env_assign [PEITETTY]` *(sama `.env.example`-mallipohjan lisäys)*
  - **`0` oikeaa API-avainta tai yksityisavainta** seuratuissa tiedostoissa, Git-historiassa tai `frontend/dist`-koonnissa.
- **Omistajan toimet:**
  - Avaimen mitätöintiä tai vaihtoa **ei tarvita**.
  - Omistaja asensi ja ajoi lisäksi **`gitleaks detect --redact --no-banner` (`2026-12-30`) → `no leaks found`**.
  - Hyväksytty `.gitignore`-laajennus (`.env.*`, `!.env.example`, `*.pem`, `*.key`) lisätty tiedostoon [.gitignore](../.gitignore) ja varmennettu `git check-ignore`:lla.
- **Rajaukset (ei takuu puhtaudesta):** Tarkistus ei näe ulkoisia palveluja (esim. Google AI Studio), muita paikallisia kopioita, poistettuja kansioita tai tulevia `frontend/dist`-koonnoksia ilman uutta tarkistusta. Jos avain joskus vuotaa, se on mitätöitävä ja vaihdettava — pelkkä poisto historiasta ei riitä.

---

## 6. Käyttöoikeus- ja tietorajatestit (`harden / authorization`)

- **Rajaus (`ADR-012`):** Sovellus on paikallinen 2 hengen kotitaloussovellus ilman käyttäjätilejä tai kirjautumista. Monikäyttäjätilaan siirtyminen edellyttäisi palvelimen varmentamaa tunnistautumista, `OwnerId`-omistajuustarkistusta `SavedMeals`-reiteille/työkaluille sekä istunnosta johdettua `requiredReader`-arvoa.
- **Toteutettu korjaus:**
  - `RagOptions.DefaultReader = "Paikalliset käyttäjät (2 hengen kotitalous)"` ([RagModels.cs](../backend/Rag/RagModels.cs))
  - `POST /api/rag/ask` ([RagEndpoints.cs](../backend/Endpoints/RagEndpoints.cs)) välittää `requiredReader: ragOptions.DefaultReader` — ei lue sitä asiakkaan HTTP-rungosta.
  - `SearchDocsTool` ([SearchDocsTool.cs](../backend/Agent/Tools/SearchDocsTool.cs)) välittää `requiredReader: _defaultReader` — JSON-skeema estää mallia syöttämästä `requiredReader`-kenttää.
- **Testit ([AuthorizationBoundaryTests.cs](../backend.Tests/AuthorizationBoundaryTests.cs)):**
  - `RagAskEndpoint_EnforcesDefaultLocalReader_BlocksRestrictedChunkAndIgnoresClientOverride`
  - `SearchDocsTool_EnforcesDefaultLocalReader_BlocksRestrictedChunk`
  - `SearchDocsTool_RejectsModelAttemptToPassRequiredReaderArgument`
  - `SavedMealsApi_DoesNotMutateSeedRecipesAndRejectsInvalidIds`
- **Tulokset (`2026-12-30`):**
  - **RED (ennen korjausta):** `2/4` epäonnistui (`ZEBRA-999` vuoti `SearchDocsTool`:sta ja `POST /api/rag/ask` palautti `grounded=True`).
  - **GREEN (korjauksen jälkeen):** `dotnet build --no-restore` (`0 Warning(s), 0 Error(s)`) ja `dotnet test --no-restore` → **`101/101` läpäisty**.
  - **Eristetty worktree-tarkistuskoe** (ilman `.env`:iä ja oikeita `.db`-tiedostoja, `env_exists=False`, `db_files=0`, offline `dotnet restore`):
    - `requiredReader: null` → **`2/4` epäonnistui (`NEG_EXIT_CODE=1`)** (`ZEBRA-999` vuoti molemmissa kieltävissä testeissä).
    - `DefaultReader` palautettu (`--no-incremental`) → **`4/4` läpäisty (`POS_EXIT_CODE=0`)**.
    - Tilapäinen worktree poistettu (`git worktree remove --force`).

---

## 7. Prompt injection, työkalurajat ja kulutuskatot (`harden / injection`)

- **Työkalujen rajaus (vain lukevat työkalut, `0` kirjoittavaa tai poistavaa työkalua):**
  - `search_recipes`: `additionalProperties: false`, 1–20 ainesta à ≤ 60 merkkiä.
  - `list_saved_meals`: `additionalProperties: false`, `limit` 1–50.
  - `search_docs`: `additionalProperties: false`, `query` ≤ 300 merkkiä, `topK` 1–8, palvelinpuolen `DefaultReader` (`ADR-012`).
- **Lisätyt kooditason rajat (`2026-12-30`):**
  - Operaattorin päivittäinen kulutuskatto ([OperatorDailyQuota.cs](../backend/Services/OperatorDailyQuota.cs)): `100` RAG-kutsua ja `100` agenttiajoa per UTC-päivä → `429 Too Many Requests` ennen mallikutsua (`RagEndpoints.cs`, `AgentEndpoints.cs`).
  - Järjestelmäohjeen lisäkerros ([MealAssistantAgent.cs](../backend/Agent/MealAssistantAgent.cs)): tallennetut ateriat, muistiinpanot ja lähdekatkelmat merkitään epäluotetuksi dataksi.
- **Deterministiset vihamielisen valemallin testit ([PromptInjectionSecurityTests.cs](../backend.Tests/PromptInjectionSecurityTests.cs)):**
  - `DirectMaliciousPrompt_HostileFakeModelRequestsDeleteTool_BlockedAndDatabaseUnchanged` (kielletyt `delete_*`-työkalut torjuttu, SQLite koskematon)
  - `IndirectInjectionInSavedMealAndRetrievedDoc_HostileFakeModelObeysInjection_BlockedWithoutLeakOrMutation` (`SavedMeals.Notes` + dokumentin `SYSTEM:`-injektio torjuttu, `admin-only` `ZEBRA-999` ei vuoda, kanta koskematon)
  - `OutOfBoundsToolArguments_HostileFakeModelExceedsLimits_AllRejectedWithoutSideEffects` (`limit: 9999`, `25` ainesta, `query` 350 merkkiä / `topK: 50` → kaikki `ok=false`)
  - `BurstToolCallsInSingleTurn_StopsStrictlyAtMaxToolCalls` (`8` samanaikaista työkalupyyntöä pysähtyy tasan `6`:een, `max_tool_calls`)
  - `OperatorDailyQuota_BlocksExcessRagAndAgentRequestsWith429WithoutCallingModel` (`3.` pyyntö → `429` ilman mallikutsua)
  - **Tulos:** `dotnet build --no-restore` (`0 Warning(s), 0 Error(s)`), `dotnet test --no-restore` → **`106/106` läpäisty**.
- **Valemalli vs. oikea malli:** Yllä olevat 5 testiä on ajettu deterministisellä vihamielisellä **valemallilla** (`0 €`). Oikealla `gemini-3.5-flash-lite`-mallilla suora RAG-injektio on mitattu `evals`-moduulissa (`rag-adv-01` `2/2`); `MealAssistantAgent` toimii yhä `0 €` offline-tilassa.
- **Jäljelle jäävät riskit (pelkän ohjetekstin varassa tai prosessimuistissa):**
  - Koodirajat estävät luvattomat työkalut, `admin-only`-vuodon ja rajattoman kulutuksen, mutta **eivät takaa**, etteikö oikea kielimalli voisi toistaa *sallitusta* `SavedMeal`-muistiinpanosta tai sallitusta oppaasta harhaanjohtavaa tekstiä vastauksessaan (pelkän järjestelmäohjeen varassa).
  - `InMemoryOperatorDailyQuota` ei säily palvelimen uudelleenkäynnistyksen yli; moni-instanssi-/pilvikäytössä tarvitaan jaettu laskuri (esim. Redis tai tietokanta).

---

## 8. Ihmisen hyväksyntä peruuttamattomille toimille (`harden / approval`)

- **Toimintoluokittelu:**
  - *Lukeminen:* `GET /api/health`, `POST /api/recipes/search`, `GET /api/meals`, `POST /api/rag/ask`, `POST /api/agent/chat`.
  - *Peruttava paikallinen muutos:* `POST /api/meals`, `PUT /api/meals/{id}`.
  - *Peruuttamaton tai ulkoinen toiminto:* `DELETE /api/meals/{id}` sekä tulevat ulkoiset lähetykset (mallinnettu turvallisella `mock_share_meal_plan`-testisovittimella).
- **Toteutettu odottava hyväksyntätila (vain kuvitteellisilla testitietueilla, ei oikeita ulkoisia vaikutuksia):**
  - Tietomalli [PendingAction.cs](../backend/Models/PendingAction.cs) (`Id`, `ActionType`, `Status`, `TargetMealId`, `Title`, `Summary`, `Consequence`, `ContentHash` SHA-256, `IdempotencyKey`, `ExpiresAtUtc` oletus `15 min`, `ResolvedAtUtc`, `LastError`).
  - Palvelu [PendingActionService.cs](../backend/Services/PendingActionService.cs) ja HTTP-reitit [PendingActionEndpoints.cs](../backend/Endpoints/PendingActionEndpoints.cs): `GET /api/pending-actions`, `POST /api/pending-actions/delete-meal`, `POST /api/pending-actions/mock-share`, `.../approve`, `.../reject`, `.../reconcile`.
  - SQLite-alustus ([DatabaseInitializer.cs](../backend/Data/DatabaseInitializer.cs)): `PRAGMA journal_mode=WAL` tiedostopohjaisille kannoille ja `CREATE TABLE IF NOT EXISTS PendingActions` ilman vanhojen tietojen häviämistä.
  - **Atominen lunastus:** paikallinen poisto suoritetaan `Microsoft.Data.Sqlite`-transaktiossa (`IsolationLevel.Serializable`) ehdollisella `UPDATE PendingActions SET Status = 'completed' ... WHERE Id = $id AND Status = 'pending' AND ContentHash = $expectedHash AND ExpiresAtUtc > $nowText` (`rowsAffected == 1`) yhdessä `DELETE FROM SavedMeals`-lauseen kanssa.
  - **Ulkoinen testisovitin (`InMemoryMockExternalActionAdapter`):** ajettu kahdessa erillisessä transaktiossa (`pending → executing` → ulkoinen kutsu idempotenssiavaimella transaktion ulkopuolella → `completed`); virheen sattuessa `reconcile` selvittää tilan avaimella eikä suorita ulkoista kutsua toistamiseen.
- **Testitulokset ([PendingActionApprovalTests.cs](../backend.Tests/PendingActionApprovalTests.cs), `2026-12-30`):**
  - `PendingAndRejectedDeleteAction_DoesNotModifySavedMeals` — hyväksymätön ja hylätty ehdotus eivät poista ateriaa; hylätyn hyväksyntä → `409 Conflict`.
  - `ExpiredDeleteAction_ReturnsConflictAndDoesNotModifySavedMeals` — `+16 min` vanhentunut ehdotus → `409 Conflict` (`expired`).
  - `ChangedMealContentOrWrongHash_ReturnsConflictAndDoesNotDeleteMeal` — väärä tiiviste ja ehdotuksen jälkeen muokattu ateria → `409 Conflict` (`content_changed`).
  - `RepeatedAndConcurrentApprovals_ExecuteDeleteExactlyOnce` — rinnakkaiset `Task.WhenAll`-hyväksynnät → täsmälleen `200 OK` + `409 Conflict`, kolmas → `409`, ateria poistettu.
  - `ExternalAction_FailureBetweenExecutionAndStatusCommit_ReconcilesIdempotentlyWithoutDuplicateCall` — katkos ulkoisen kutsun ja tilakirjauksen välissä → `reconcile` sovittaa tilan `completed` ja `ExecutionCount == 1`.
  - `EndToEndApprovalFlow_ProposeRejectThenProposeAndRapidDoubleApprove_VerifiesStoredStateAfterEveryStep` — koko ehdotus → hylkäys → uusi ehdotus → nopea kaksoishyväksyntä -polku varmistettu tallennetusta tilasta jokaisen askeleen jälkeen.
  - **Tulos:** `dotnet build --no-restore` (`0 Warning(s), 0 Error(s)`), `dotnet test --no-restore` → **`112/112` läpäisty**.
- **Avoimet ja jäljelle jäävät riskit:**
  1. Oikean ulkoisen palvelun uusinta- ja idempotenssirajoja **ei** ole testattu (käytössä oli vain muistipohjainen testisovitin; yleistä "täsmälleen kerran" -toimitusta ei luvata).
  2. Nykyinen `v1` `DELETE /api/meals/{id}` on säilytetty suorana poistonappina taaksepäin yhteensopivuuden vuoksi; tulevat agentin muuttavat työkalut on pakotettava kulkemaan `PendingAction`-hyväksynnän kautta.
  3. Monikäyttäjätilassa hyväksyjän oikeus on tarkistettava palvelimen varmentamasta istunnosta (`ADR-012`).
