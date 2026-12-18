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

## 3. Hakutulosten arviointitaulukko *(täydennetään `retrieval`- ja `permission-tests`-vaiheissa)*

| Kysymys | Odotettu lähde / tulos | Löytynyt sijaluku | Hakupiste | Tila / huomio |
| --- | --- | --- | --- | --- |
| `Q1` | `sailyvyys-ja-pakastusopas.md` | *Odottaa toteutusta* | — | — |
| `Q2` | `havikki-ja-korvausopas.md` | *Odottaa toteutusta* | — | — |
| `Q3` | `arkiruoan-suunnitteluopas.md` | *Odottaa toteutusta* | — | — |
| `Q4` | Ei vastausta aineistossa | *Odottaa toteutusta* | — | — |
| `Q5` | Ei vastausta aineistossa | *Odottaa toteutusta* | — | — |
