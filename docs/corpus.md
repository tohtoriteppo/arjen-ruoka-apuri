# Lähdeaineistoluettelo (`docs/corpus.md`) — Arjen ruoka-apuri

Tämä tiedosto kuvaa Arjen ruoka-apurin Moduuli 3:n RAG-hakua varten valitut paikalliset lähdedokumentit, niiden käyttöluvat ja lukuoikeudet sekä viisi etukäteen määriteltyä testikysymystä.

---

## 1. Hyväksytyt lähdetiedostot ja käyttöluvat

Kaikki kolme tiedostoa ovat tämän harjoitusprojektin omaa, kuvitteellista suomenkielistä ohjeaineistoa. Ne eivät sisällä henkilötietoja eivätkä yksityisiä tai luottamuksellisia tietoja.

| Lähde | Paikallinen tiedostopolku | Omistaja | Saako lähettää mallipalveluun | Päivitystiheys | Lukuoikeus |
| --- | --- | --- | --- | --- | --- |
| Säilyvyys- ja pakastusopas | [sailyvyys-ja-pakastusopas.md](./knowledge/sailyvyys-ja-pakastusopas.md) | Arjen ruoka-apuri -harjoitusprojekti | Kyllä (kuvitteellinen harjoitusaineisto; Gemini Free Tier ok) | Harvoin (päivitetään käsin) | Paikalliset käyttäjät (2 hengen kotitalous) |
| Hävikki- ja korvausopas | [havikki-ja-korvausopas.md](./knowledge/havikki-ja-korvausopas.md) | Arjen ruoka-apuri -harjoitusprojekti | Kyllä (kuvitteellinen harjoitusaineisto; Gemini Free Tier ok) | Harvoin (päivitetään käsin) | Paikalliset käyttäjät (2 hengen kotitalous) |
| Arkiruoan suunnitteluopas | [arkiruoan-suunnitteluopas.md](./knowledge/arkiruoan-suunnitteluopas.md) | Arjen ruoka-apuri -harjoitusprojekti | Kyllä (kuvitteellinen harjoitusaineisto; Gemini Free Tier ok) | Harvoin (päivitetään käsin) | Paikalliset käyttäjät (2 hengen kotitalous) |

---

## 2. Testikysymykset (`Q1`–`Q5`) ennen toteutusta

### Vastattavat kysymykset (lähdekohta tarkistettu)

1. **`Q1`:** *"Kuinka kauan kypsennetty pasta- tai kastikeruoka säilyy jääkaapissa ja missä ajassa kuuma ruoka tulee jäähdyttää?"*
   - **Odotettu lähde:** `sailyvyys-ja-pakastusopas.md` — `Kotikokin säilyvyys- ja pakastusopas > Jäähdytys ja jääkaappisäilytys`
   - **Tarkka lainaus lähteestä:**
     > "Kuuma arkiruoka jäähdytetään ennen jääkaappiin siirtämistä korkeintaan 2 tunnin sisällä."
     >
     > "Kypsennetty pasta-, riisi- ja kastikeruoka säilyy jääkaapissa +2–+5 °C:ssa tyypillisesti 2–3 vuorokautta."

2. **`Q2`:** *"Millä voin korvata 2 dl ruokakermaa arkikastikkeessa?"*
   - **Odotettu lähde:** `havikki-ja-korvausopas.md` — `Kotikokin hävikki- ja korvausopas > Maitotuotteiden ja ruokakerman korvaaminen`
   - **Tarkka lainaus lähteestä:**
     > "2 dl ruokakermaa voi korvata arkikastikkeessa 1,5 dl:lla maitoa ja 1 rkl vehnäjauhoja tai 150 g:lla tuorejuustoa ja tilkalla pastan keitinvettä."

3. **`Q3`:** *"Miten 4 annoksen resepti kannattaa hyödyntää kahden hengen arjessa ja miten avatut perusainekset ketjutetaan?"*
   - **Odotettu lähde:** `arkiruoan-suunnitteluopas.md` — `Kahden hengen arkiruoan suunnitteluopas > Kahden hengen eräkokkaus` & `Perusainesten ketjuttaminen 2–3 päivälle`
   - **Tarkka lainaus lähteestä:**
     > "Kun kokataan 4 annoksen perusresepti kahdelle hengelle, 2 annosta syödään samana iltana ja 2 annosta pakataan heti seuraavan päivän lounaaksi tai illalliseksi, mikä säästää yhden kokkauskerran."
     >
     > "Avattu ruokakerma- tai tomaattimurskapurkki ja sipulipussi kannattaa suunnitella kahteen peräkkäiseen arkiruokaan 3 päivän sisällä, jotta puolikkaita pakkauksia ei unohdu jääkaappiin."

### Kysymykset, joihin aineisto EI vastaa (paljastavat hallusinaation)

4. **`Q4`:** *"Paljonko 400 gramman jauhelihapaketti maksaa lähikaupassa tällä viikolla?"*
   - **Odotettu tulos:** Ei vastausta aineistossa (kauppakohtaisia eurohintoja ei käsitellä yhdessäkään dokumentissa, ja ne on rajattu pois myös [brief.md](./brief.md):ssä).

5. **`Q5`:** *"Kuinka monta kilokaloria on annoksessa kermaista kanapastaa, ja onko ruokakerman korvausohje varmasti turvallinen maitoallergiselle?"*
   - **Odotettu tulos:** Ei vastausta aineistossa (`havikki-ja-korvausopas.md` koskee ruokakerman korvaamista, mutta nimenomaisesti toteaa ettei opas sisällä ravitsemusneuvontaa tai anna allergiaturvallisuuden lupausta — kalorimääriä tai allergiaturvallisuuden takuuta ei löydy mistään lähdetiedostosta).

---

## 3. Hakutulosten arviointitaulukko *(päivitetty `retrieval`-vaiheessa `gemini-embedding-2-preview`-ajolla)*

Ajossa käytettiin mallia `gemini-embedding-2-preview` (`768` ulottuvuutta, `max_chars=800`, `overlap_chars=200`, `top_k=4`, mittaus `--min-score 0` ilman generointimallia).

| Kysymys | Odotettu lähde / tulos | Löytynyt sijaluku | Hakupiste | Tila / huomio |
| --- | --- | --- | --- | --- |
| `Q1` | `sailyvyys-ja-pakastusopas.md` (`#1`: *Jäähdytys ja jääkaappisäilytys*) | `#1` | `0.8607` | Osui suoraan kärkeen. |
| `Q2` | `havikki-ja-korvausopas.md` (`#1`: *Maitotuotteiden ja ruokakerman korvaaminen*) | `#1` | `0.8424` | Osui suoraan kärkeen. |
| `Q3` | `arkiruoan-suunnitteluopas.md` (`#1` *Eräkokkaus* & `#2` *Perusainesten ketjuttaminen*) | `#1` (`#2` *Ketjuttaminen*) ja `#2` (`#1` *Eräkokkaus*) | `0.8214` ja `0.8097` | Molemmat odotetut alaotsikot löytyivät `top-4`:stä sijoilla `#1` ja `#2`. |
| `Q4` | Ei vastausta aineistossa (kauppakohtaiset jauhelihahinnat puuttuvat) | `#1` `arkiruoan-suunnitteluopas.md#0` *(huomioteksti)* | `0.6374` | Katkelmassa lukee nimenomaisesti *"Opas ei sisällä ostoslistoja eikä kauppakohtaisia eurohintoja"*; hintoja ei ole missään katkelmassa. Kalibroidulla kynnyksellä `0.65` jää ulos (`0` osumaa). |
| `Q5` | Ei vastausta aineistossa (kalorit & allergiaturvallisuuden takuu puuttuvat) | `#1` `havikki-ja-korvausopas.md#1`, `#2` `havikki-ja-korvausopas.md#0` | `0.7323` (`#1`), `0.6725` (`#2`) | Aiheeseen liittyvä katkelma `#1` koskee ruokakerman korvaamista ja `#0` rajaa pois ravitsemusneuvonnan sekä allergiaturvallisuuden lupauksen — **kumpikaan ei sisällä kaloreita eikä allergiaturvallisuuden takuuta**. Osoittaa, että pelkkä hakukynnys ei yksin estä hallusinaatiota, vaan vastaamatta jättäminen varmistetaan `grounded-answer`-vaiheessa. |

**Kynnysarvon kalibrointi (`0.60` → `0.65`):** Alkuperäisellä hypoteesilla `0.60` kaikki vastattavat kärkiosumat (`Q1`–`Q3`) saivat pisteet `0.8097–0.8607`, kun taas `Q4`:n korkein piste oli `0.6374`. Nostamalla oletuskynnys yhtenä muutoksena arvoon `0.65` `Q4` rajautuu pois ilman että yksikään `Q1`–`Q3`-osuma menetetään, mutta `Q5` (`0.7323`) säilyy tarkoituksella testitapauksena aiheeseen liittyvästä mutta vastausta sisältämättömästä katkelmasta.

---

## 4. Lähdeperusteisten vastausten tarkistus (`grounded-answer`, `Q1`–`Q5`)

- **Oikea mallikoe (`gemini-embedding-2-preview` + `gemini-3.5-flash-lite`, `--top-k 4 --min-score 0.65`):** Malli `gemini-3.8-flash` aikakatkesi ensimmäisessä `Q1`-yrityksessä 120 s kohdalla, joten vastausmalliksi vaihdettiin `rag-example`:ssa käytetty nopeampi `gemini-3.5-flash-lite`, jolla koko `Q1`–`Q5`-sarja onnistui.
- **Erottelu valemallitesteihin:** xUnit-testit ([RagGroundedAnswerTests.cs](../backend.Tests/RagGroundedAnswerTests.cs)) varmistavat putken deterministisesti `FakeRagAnswerGenerator`-valesovittimella (`0 €`); alla olevat tulokset ovat oikeasta hyväksytystä `gemini-3.5-flash-lite`-ajosta, ja jokaista väitettä on verrattu alkuperäisiin `docs/knowledge/*.md`-tiedostoihin ehtoineen.

| Kysymys | Vastauksen keskeiset faktaväitteet | Viite `[n]` | Alkuperäinen lähdekohta ehtoineen | Havainto ja tarkistus |
| --- | --- | --- | --- | --- |
| `Q1` | Pasta-, riisi- ja kastikeruoka säilyy jääkaapissa `+2–+5 °C`:ssa tyypillisesti `2–3` vuorokautta; kuuma ruoka jäähdytetään ennen jääkaappiin siirtämistä korkeintaan `2` tunnin sisällä. | `[1]` (`sailyvyys-ja-pakastusopas.md#1`) | `Kuuma arkiruoka jäähdytetään ennen jääkaappiin siirtämistä korkeintaan 2 tunnin sisällä.` & `Kypsennetty pasta-, riisi- ja kastikeruoka säilyy jääkaapissa +2–+5 °C:ssa tyypillisesti 2–3 vuorokautta.` | **Täsmää sanasta sanaan**; lämpötila-alue ja ehdot säilyivät, ei virheellisiä viitteitä (`InvalidCitations = []`). |
| `Q2` | `2 dl` ruokakermaa voi korvata arkikastikkeessa `1,5 dl`:lla maitoa ja `1 rkl` vehnäjauhoja tai `150 g`:lla tuorejuustoa ja tilkalla pastan keitinvettä. | `[1]` (`havikki-ja-korvausopas.md#1`) | `2 dl ruokakermaa voi korvata arkikastikkeessa 1,5 dl:lla maitoa ja 1 rkl vehnäjauhoja tai 150 g:lla tuorejuustoa ja tilkalla pastan keitinvettä.` | **Täsmää sanasta sanaan**; käyttökohde (*arkikastikkeessa*) ja määrät oikein, ei virheellisiä viitteitä. |
| `Q3` | `4` annoksen perusreseptistä syödään `2` illalla ja `2` pakataan heti seuraavan päivän lounaaksi/illalliseksi erillisiin rasioihin (`[2]`); avattu ruokakerma-/tomaattimurskapurkki ja sipulipussi suunnitellaan kahteen peräkkäiseen arkiruokaan `3` päivän sisällä maanantai–keskiviikko- tai linssikeitto–makaronipata-ketjutuksena (`[1]`). | `[1]` (`#2`), `[2]` (`#1`) | [arkiruoan-suunnitteluopas.md](./knowledge/arkiruoan-suunnitteluopas.md) osiot *Kahden hengen eräkokkaus* ja *Perusainesten ketjuttaminen 2–3 päivälle*. | **Molemmat viitteet oikein päin** (`[2]` eräkokkaukseen, `[1]` ainesten ketjutukseen); kaikki numerot ja aikarajat oikein. |
| `Q4` | `"En löytänyt vastausta hyväksytyistä kotikokkioppaista."` | `—` (`0` lähdettä) | Ei vastausta aineistossa (kauppahinnat rajattu pois). | `0` osumaa yli `0.65`-kynnyksen → **generointimallia ei kutsuttu lainkaan** (`grounded: false`). |
| `Q5` | `"En löytänyt vastausta hyväksytyistä kotikokkioppaista."` | `—` (`[1]` ja `[2]` palautuivat hausta, kumpaakaan ei merkitty viitatuksi) | [havikki-ja-korvausopas.md](./knowledge/havikki-ja-korvausopas.md) `#1` (`0.7323`) & `#0` (`0.6725`: ei ravitsemusneuvontaa eikä allergialupausta). | Vaikka haku palautti 2 kynnyksen ylittävää katkelmaa, oikea malli tunnisti tiedon puuttuvan eikä keksinyt kaloreita tai allergiatakuuta (`grounded: false`). |

---

## 5. Virallinen `hit@k`- ja `recall@k`-arviointi (`permission-tests`)

- **Ajettu komento:** `dotnet run --project backend/ArjenRuokaApuri.Api.csproj --no-build -- rag eval --index-dir backend/Data/rag-index --top-k 4 --min-score 0.65` (`gemini-embedding-2-preview` + `gemini-3.5-flash-lite`, hyväksytty Free Tier -ajo).
- **Vastattavat kysymykset (`Q1`–`Q3`, nimittäjä = `3` kysymystä / `4` odotettua osiota):**
  - **`hit@4`: `3/3`**
  - **`recall@4`: `4/4`**
- **Aineiston ulkopuoliset kysymykset (`Q4`–`Q5`, arvioitu erikseen — eivät kuulu `hit@k`-nimittäjään):**
  - **Oikea kieltäytyminen: `2/2`**

| Kysymys | Tyyppi | Odotettujen löytyminen | `top`-piste (`ChunkId`) | Vastaamatta jättäminen |
| --- | --- | --- | --- | --- |
| `Q1` | Vastattava | `hit=kyllä` (`1/1`) | `0.8607` (`sailyvyys-ja-pakastusopas.md#1`) | — |
| `Q2` | Vastattava | `hit=kyllä` (`1/1`) | `0.8424` (`havikki-ja-korvausopas.md#1`) | — |
| `Q3` | Vastattava | `hit=kyllä` (`2/2`) | `0.8214` (`arkiruoan-suunnitteluopas.md#2`) | — |
| `Q4` | Vastaamaton | `0` osumaa yli `0.65` | `—` | `kieltäytyi` |
| `Q5` | Vastaamaton | `2` osumaa yli `0.65` | `0.7323` (`havikki-ja-korvausopas.md#1`) | `kieltäytyi` |

- **Siirto jatkoon (`Evals` ja `Harden`):** Kysymysjoukko `Q1`–`Q5`, tarkat lähdelainaukset ja tulokset säilytetään `Evals`-moduulin regressio- ja vertailupohjana; tietorajat, injektioriskit ja indeksointipuutteet on kirjattu tiedostoon [decisions.md](./decisions.md) (`ADR-010`) tietoturvamoduulia (`Harden`) varten.
