# F5 — Kotikokin oppaiden RAG-haku ja lähdeviitteet

- **Tila:** Toteutettu ja katselmoitu (Moduuli 3; paikallinen 2 hengen harjoitusaineisto)
- **Liittyvät AC-tunnisteet:** `AC-12`, `AC-13`, `AC-14`, `AC-15`

## 1. Tavoite

Antaa kotikokille selkeä, numeroituihin lähdeviitteisiin (`[1]`, `[2]`) perustuva vastaus ruoan säilyvyydestä, pakastamisesta, hävikin vähentämisestä, ainesten korvaamisesta ja arkiruoan suunnittelusta pelkästään hyväksytyn paikallisen lähdeaineiston ([corpus.md](../../corpus.md)) perusteella — ja kertoa rehellisesti, jos aineisto ei sisällä vastausta.

## 2. Toiminta ja säännöt

- **Sallittu lähdeaineisto:** Vain tiedostossa [corpus.md](../../corpus.md) luetellut ja hyväksytyt tiedostot (`docs/knowledge/*.md`).
- **Indeksointi ja pilkkominen:**
  - Markdown-tiedostot pilkotaan otsikkopolkujen ja koon mukaan säilyttäen alkuperäinen teksti sanasta sanaan sekä metatiedot (`document`, `title`, `chunkId`, dokumentin `sha256`-tiiviste ja lukuoikeustieto).
  - Indeksin tallennuskansio on valittavissa, jotta muutos-, poisto- ja virhetestit ajetaan erillisessä testi-indeksissä.
- **Haku (`top-k` + kynnys):**
  - Kysymys vektoroidaan samalla embedding-asetuksella kuin dokumentit; haetaan enintään `top-k` lähintä katkelmaa kosinisamankaltaisuudella ja kynnyksellä.
  - Hakutulos palauttaa aina lähteen tiedostonimen, otsikkopolun, katkelmatunnisteen, samankaltaisuuspisteen ja alkuperäisen tekstin.
- **Lähdeviitteet ja vastaamatta jättäminen:**
  - Lähdeteksti annetaan mallille datana erillään järjestelmäohjeista (`[1]`, `[2]`...).
  - Jos yksikään katkelma ei ylitä kynnystä (tai liitäntä on suora vastausreitti), turhaa generointikutsua ei tehdä, vaan palautetaan selkeä ilmoitus ettei vastausta löytynyt aineistosta. Jos haku on kytketty agentin `search_docs`-työkaluksi, työkalu palauttaa tyhjän lähdelistan ja tiedon puuttuvasta tuesta.
  - Vaikka haku palauttaisi aiheeseen liittyvän katkelman, malli ei saa keksiä siihen puuttuvaa faktaa (esim. kaloreita tai eurohintoja).
- **Lähteiden elinkaari:** Dokumentin muuttuessa indeksi päivittyy, poistetun dokumentin katkelmat eivät enää palaudu ja epäonnistunut indeksointi näkyy virheenä (ei valheellisena ajantasaisuutena).

## 3. UI- ja rajapintatilat

- **Alkutila:** Kyselykenttä ohjeellisella esimerkkikysymyksellä (*"Kysy säilyvyydestä, pakastamisesta tai ainesten korvaamisesta..."*).
- **Lataus:** Hakupainike estetty käsittelyn ajan.
- **Onnistunut näkymä:** Vastaus numeroiduilla lähdeviitteillä (`[1]`) sekä avattava/näkyvä lähdelista (dokumentti, otsikko, pistemäärä ja katkelmateksti).
- **Ei vastausta aineistossa:** Selkeä ilmoitus, ettei tietoa löytynyt lähdeoppaista (ilman keksittyjä väitteitä).
- **Virhetila:** Selkeä suomenkielinen virheilmoitus (esim. tyhjä indeksi, puuttuva API-avain tai kiintiövirhe `429`) ilman pinojälkiä tai salaisuuksia.

## 4. Tiedot ja rajapinnat

- **Suunniteltu rakenne (`retrieval`-vaiheessa):** `backend/Rag/` (tai yhteensopiva rakenne `backend/`-projektissa; `endpoints`/työkaluliitäntä tarkennetaan `grounded-answer`-vaiheessa).
- **Testattavuus ilman kuluja:** Valesovittimet (`FakeRagEmbedder`, `FakeRagGenerator`) deterministisiin yksikkö- ja elinkaaritesteihin; oikeat embedding- ja mallikutsut ajetaan vain hyväksytyllä `docs/knowledge/`-harjoitusaineistolla käyttäjän luvalla.

## 5. Rajaukset

- Ei ostoslistoja tai kauppakohtaisia eurohintoja.
- Ei ravitsemusneuvontaa (kalorit, makrot, terveysväittämät) eikä allergiaturvallisuuden lupausta.
- Ei yksityisiä tai organisaation sisäisiä asiakirjoja ilman suojausta (paikallinen 2 hengen kotitalouden harjoitusaineisto).

## 6. Hyväksymiskriteerit ja tarkistusmenetelmät

| Tunniste | Lupaus | Tarkistusmenetelmä |
| --- | --- | --- |
| **AC-12** | Pilkkominen, indeksointi ja `top-k`-haku palauttavat kunkin osuman lähteen, otsikkopolun, katkelmatunnisteen, pisteen ja alkuperäisen tekstin, ja indeksi tukee valittavaa hakemistoa. | xUnit-testit pilkkomiselle ja haulle (valesovitin) + dokumentoitu hakukoe `Q1`–`Q5`. |
| **AC-13** | Vastaus käyttää numeroituja lähdeviitteitä (`[1]`), viitetunnisteet kohdistuvat todellisiin palautettuihin katkelmiin, ja tyhjä/kynnyksen alittava haku sekä liittyvä mutta riittämätön katkelma eivät johda keksittyyn vastaukseen. | xUnit-testit viitteille ja tyhjälle/riittämättömälle haulle + väitteiden tarkistus alkuperäistä lähdettä vasten. |
| **AC-14** | Vastattaville kysymyksille (`Q1`–`Q3`) on mitattu `hit@k` osoittajalla ja nimittäjällä, ja aineiston ulkopuoliset kysymykset (`Q4`–`Q5`) on arvioitu erikseen tiedostossa [corpus.md](../../corpus.md). | Arviointiajo ja tulosten kirjaus tiedostoon `docs/corpus.md`. |
| **AC-15** | Erillisellä testi-indeksillä muuttunut dokumentti päivittyy, poistettu dokumentti ei enää palaudu ja epäonnistunut indeksointi näkyy virheenä; lukuoikeusrajaus on kirjattu. | xUnit-elinkaaritestit erillisellä testi-indeksillä + katselmointi. |
