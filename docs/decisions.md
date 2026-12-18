# Arkkitehtuuri- ja suunnittelupäätökset — Arjen ruoka-apuri

Tämä tiedosto kirjaa keskeiset arkkitehtuuri- ja rajauspäätökset perusteluineen.

---

## ADR-001: Agentin ydintehtäväksi keskusteleva arkiruoka- ja korvausehdottaja (`F4`)

- **Päätös:** Valitaan Moduuli 2:n agenttiominaisuuden ydintehtäväksi keskusteleva arkiruoka- ja korvausehdottaja (Vaihtoehto A, [F4-meal-assistant-agent/spec.md](./features/F4-meal-assistant-agent/spec.md)).
- **Perustelu:** Ratkaisee suoraan v1:n keskeisen käytännön tarpeen (vapaamuotoinen suomenkielinen syöte, taivutusmuodot ja korvausideat puuttuville aineksille) selkeällä, testattavalla rajauksella. Useamman päivän hävikkisuunnittelu ja tallennettujen aterioiden kierto ovat toteutettavissa jatkossa samojen lukevien työkalujen ja runtime-Skillin avulla ilman arkkitehtuurimuutosta.
- **Vaihtoehdot:** Usean päivän suunnittelija tai pelkkä tallennettujen aterioiden kiertoavustin olisivat olleet joko liian laajoja ensimmäiseksi agenttikierrokseksi tai riippuvaisia suuresta määrästä valmiiksi tallennettuja aterioita.

## ADR-002: Aloitus vain lukevilla työkaluilla

- **Päätös:** Agentti saa aluksi vain lukevat työkalut (`search_recipes` ensin, sen rinnalle `list_saved_meals`). Tietokantaa muuttavia työkaluja ei toteuteta `F4`:ssä.
- **Perustelu:** Pienentää virhe- ja kaksoiskappaleriskiä; käyttäjä tarkistaa ja tallentaa aterian yhä hallitusti `F2`/`F3`-lomakkeen kautta. Kirjoittava työkalu voidaan lisätä myöhemmin erillisellä hyväksynnällä ja eksplisiittisellä käyttäjävahvistuksella.

## ADR-003: Agenttikerroksen sijoitus kansioon `backend/Agent/` (.NET 10)

- **Päätös:** Toteutetaan sovelluksen oma agenttikerros C#/.NET 10 -pinoon kansioon `backend/Agent/` (eikä erilliseen Python-palveluun).
- **Perustelu:** [IRecipeSearchService](../backend/Services/IRecipeSearchService.cs) ja [ISavedMealService](../backend/Services/ISavedMealService.cs) ovat jo HTTP-riippumattomia C#-palveluita EF Coren ja SQLiten päällä. Sama prosessi ja xUnit-testipaketti ([backend.Tests/](../backend.Tests/)) pitävät kehitysympäristön yksinkertaisena ja kytkennän suorana.

## ADR-004: Erilliset silmukkarajat ja valemallitestit ennen oikeita mallikutsuja

- **Päätös:** Agenttisilmukka valvoo erikseen mallikierroksia (`≤ 4`), työkalusuorituksia (`≤ 6`) ja kokonaisaikaa (`≤ 20 s`), ja testataan ensin deterministisesti valemallilla (`FakeLlmClient`) ennen hyväksyttyä oikeaa malliajoa.
- **Perustelu:** Estää loputtomat työkalusilmukat, hallitsee kustannukset ja tekee reuna- ja aikakatkaisutapauksista toistettavasti testattavia ilman ulkoista verkko- tai API-avainriippuvuutta.

## ADR-005: Työkalukääreen tiukka skeemavalidointi ja virhejaottelu (`SearchRecipesTool`)

- **Päätös:** `SearchRecipesTool` validoi argumentit tiukalla skeemalla (`additionalProperties: false`, 1–20 ainesta à ≤ 60 merkkiä) ennen palvelukutsua, palauttaa odotetut syötevirheet mallille jäsenneltynä `{ ok: false, error }` -datana ja antaa odottamattomien järjestelmäpoikkeusten nousta kutsujalle.
- **Perustelu:** Kielimalli voi korjata virheellisen työkalukutsun saadessaan selkeän rakenteisen virheilmoituksen, kun taas ohjelmointi- tai tietokantavirheiden peittäminen onnistumiseksi johtaisi hiljaisiin vikoihin ja vääriin tulkintoihin.

## ADR-006: Historian rajaus, 2 hengen yhteinen kanta ja 0 € offline-/valemallilinjaus

- **Päätös:** Keskusteluhistoria rajataan enintään 10 viimeisimpään vuoroon (20 viestiä) pyynnön/istunnon muistissa ilman chat-viestien tallennusta tietokantaan, pysyvä ateriatieto säilyy yhteisessä paikallisessa SQLite-kannassa (2 hengen kotitalouskäyttö ilman käyttäjätilejä), ja `IAgentLlmClient` pidetään tässä vaiheessa `0 €` -linjalla (`OfflineAgentLlmClient` ajossa + `FakeLlmClient` testeissä).
- **Perustelu:** Erottaa lyhytaikaisen keskusteluhistorian sovelluksen pysyvistä tiedoista (`SavedMeals`), palvelee suoraan 2 hengen yhteistä arkea ilman keksittyä kirjautumista ja täyttää silmukan sekä rajojen testauksen ilman API-kuluja; oikea ilmainen tai maksullinen LLM-sovitin on kytkettävissä myöhemmin vaihtamalla vain `IAgentLlmClient`-toteutus.

## ADR-007: Yksi agentti riittää `F4`:lle (ei erillistä aliagenttia tässä vaiheessa)

- **Päätös:** `F4`-arkiruoka-avustimeen ei rakenneta erillistä aliagenttia; `MealAssistantAgent` kutsuu suoraan molempia kevyitä lukevia työkaluja (`search_recipes` ja `list_saved_meals`) ja saa toimintaohjeet runtime-Skillistä (`backend/Agent/Skills/*.md`).
- **Perustelu:** Esimerkin (`agent-example/subagents/note_summarizer.py`) erillinen prosessiraja on järkevä silloin, kun osatehtävä tarvitsee oman kontekstinsa ja itsenäisen tarkistettavan JSON-tuloksen (kuten laajan muistiinpanomassan tiivistys). Arjen ruoka-apurin 12 reseptin haku ja käyttäjän tallennettujen aterioiden listaus ovat nopeita, saman kyselyn sisäisiä lukuja, joissa erillinen prosessialue toisi vain turhaa viivettä ja lisäkustannuksia.
- **Tuleva aliagenttiehdokas (vaatii erillisen hyväksynnän):** Jos sovellukseen lisätään myöhemmin koko viikon (5–7 päivän) hävikkiruokalistan suunnittelija tai Moduuli 3:n erillinen RAG-lähdeaineistotiivistäjä, se on luonteva eriyttää omaksi aliagentikseen.

## ADR-008: RAG-haun toteutus .NET 10:llä (`backend/Rag/`) ja pilkkomis-/hakuasetusten perustelut (`F5`)

- **Päätös:** Toteutetaan Moduuli 3:n RAG-putki (`MarkdownChunker`, `CorpusCatalogLoader`, `GeminiRagEmbedder`, `SqliteVectorStore`, `RagRetrievalService`, `RagCliRunner`) C#/.NET 10 -pinoon kansioon [backend/Rag/](../backend/Rag/) asetuksilla `max_chars = 800`, `overlap_chars = 200`, `top_k = 4`, `min_score = 0.65`, embedding-malli `gemini-embedding-2-preview` (`768` ulottuvuutta) ja paikallinen SQLite-vektorivarasto (`backend/Data/rag-index/rag.db`, `.gitignore`-suojattu).
- **Perustelu toteutusalustalle ja varastolle:** Samassa .NET 10 -pinossa pysyminen (`ADR-003`) mahdollistaa suoran kytkennän `MealAssistantAgent`:iin (`search_docs`) eikä tuo uusia NuGet-riippuvuuksia (`Microsoft.Data.Sqlite` ja `HttpClient` ovat jo käytössä). Valittava indeksihakemisto sallii erilliset testi-indeksit muutos-, poisto- ja virhetesteille.
- **Perustelu pilkkomiselle (`800` / `200`):** Kaikki kolme hyväksyttyä opasta (`docs/knowledge/*.md`) ovat selkeästi otsikoitua Markdownia, jonka `##`-osiot ovat `200–460` merkkiä pitkiä (`12` katkelmaa yhteensä). `max_chars = 800` ja `overlap_chars = 200` pitävät jokaisen alaotsikon kokonaisena ilman tarvetta LLM-pohjaiselle semanttiselle pilkkomiselle ja pilkkovat mahdolliset pidemmät tulevat osiot kappale- ja virkerajoista.
- **Perustelu `top_k = 4` ja kynnyksen nostolle (`0.60 → 0.65`):** Oikean `gemini-embedding-2-preview`-kokeen perusteella vastattavat `Q1`–`Q3`-kärkiosumat (myös 2-osioinen `Q3`) osuivat sijoille `#1`–`#2` pisteillä `0.8097–0.8607`, kun taas `Q4`:n (aineiston ulkopuolinen hintakysymys) korkein osuma oli `0.6374` ja `Q5`:n (kalori-/allergiakysymys, jossa esiintyy sana *ruokakerma*) korkein osuma oli `0.7323`. `top_k = 4` riittää moniosioisiin kysymyksiin pienellä kohinalla. Kynnyksen säätö `0.60 → 0.65` (yhden asetuksen hypoteesi) suodattaa `Q4`:n pois vaarantamatta yhtäkään `Q1`–`Q3`-osumaa ja säilyttää `Q5`:n aitona *aiheeseen liittyvä mutta riittämätön katkelma* -testitapauksena `grounded-answer`-vaiheeseen.

## ADR-009: Kaksi RAG-liitäntää (`POST /api/rag/ask` + `search_docs`) ja vastausmalli (`F5`)

- **Päätös:** Toteutetaan saman `IRagRetriever`-palvelun päälle sekä suora vastausreitti ([RagAnswerService.cs](../backend/Rag/RagAnswerService.cs), `POST /api/rag/ask`, CLI `rag ask`) että `MealAssistantAgent`:n lukeva työkalu `search_docs` ([SearchDocsTool.cs](../backend/Agent/Tools/SearchDocsTool.cs)). Oletusvastausmalliksi valitaan `gemini-3.5-flash-lite` (vaihdettavissa `GEMINI_GENERATION_MODEL`-ympäristömuuttujalla).
- **Perustelu liitännöille ja tyhjän haun vastuunjaolle:** Suora `POST /api/rag/ask` palvelee nopeita kotikokkioppaiden kysymyksiä (ja tulevaa käyttöliittymäosiota) ja ohittaa generointimallin kutsun kokonaan, jos haku palauttaa `0` osumaa yli `0.65`-kynnyksen. Agentin `search_docs` puolestaan antaa `MealAssistantAgent`:ille saman tietolähteen tiukalla JSON-skeemalla ja palauttaa tyhjässä haussa `{ ok: true, supported: false, count: 0, sources: [] }` ilman vaatimusta siitä, että koko agenttikeskustelussa olisi nolla mallikutsua.
- **Perustelu lähde-erottelulle ja viitevalidoinnille:** Lähdetekstit annetaan `RagGroundingRules`-rakenteessa `<lahteet>`-datana erillään `system_instruction`-säännöistä, ja `[n]`-viitteet tarkistetaan palautettuun `1..N`-listaan (`InvalidCitations`).
- **Perustelu mallivalinnalle (`gemini-3.5-flash-lite`):** Ensikokeilussa `gemini-3.8-flash` aikakatkesi `Q1`-pyynnössä 120 s kohdalla (`HttpClient.Timeout`), kun taas `rag-example`:n käyttämä kevyt `gemini-3.5-flash-lite` vastasi kaikille `Q1`–`Q5`-kysymyksille nopeasti ja noudatti lähdeviite- ja kieltäytymissääntöjä (`Q5`).
