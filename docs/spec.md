# Arjen ruoka-apuri — Päämäärittely (v1)

## 1. Yleiskuva ja lähtökohta

**Arjen ruoka-apuri** auttaa kiireistä kotikokkia keksimään nopeasti edullisia arkiruokia kaapista jo löytyvistä raaka-aineista, jotta suunnitteluun kuluu vähemmän aikaa ja ruokahävikki pysyy pienenä.

Tämä päämäärittely pohjautuu projektikuvaukseen [brief.md](file:///c:/Users/sotil/Documents/AIProjekti/docs/brief.md). Keskustelussa sovittiin, että erillistä klikattavaa prototyyppiä (`prototype/`) ei tehdä ennen päämäärittelyä, vaan siirrytään suoraan päämäärittelyyn ja tarkennetaan sitä tarvittaessa ominaisuuskohtaisten määrittelyjen yhteydessä.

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
- Paikallinen reseptitietokanta, jossa on valmiina 10–15 edullista suomenkielistä arkireseptiä (seed-data).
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

### Yleinen hyväksymiskriteeri (sovellusrunko ja rajaukset)

| Tunniste | Kuvaus | Tarkistusmenetelmä |
| --- | --- | --- |
| **AC-7** | Sovellus käynnistyy ja toimii paikallisesti ilman pilvi- tai LLM-avaimia, eikä käyttöliittymä anna ravitsemusneuvontaa tai allergiaturvallisuuden lupausta. | Paikallinen käynnistyssavutesti + käyttöliittymän katselmointi. |

---

## 5. Keskeiset tiedot (tietomalli)

### `Recipe` (reseptipohja tietokannassa)
- `Id`: yksilöllinen tunniste
- `Title`: reseptin nimi (esim. *"Kermainen kanapasta"*)
- `Ingredients`: lista reseptin perusraaka-aineista (esim. nimi ja määrä/yksikkö tekstimuodossa)
- `Instructions`: lyhyt valmistusohje
- `PrepMinutes`: arvioitu valmistusaika minuutteina
- `DefaultServings`: oletusannosmäärä
- `PriceTier`: arvioitu hintataso (esim. `Edullinen`, `Keskihintainen`)

### `RecipeMatchResult` (hakutuloskortin tietorakenne)
- `Recipe`: reseptin perustiedot (`Id`, `Title`, `PrepMinutes`, `DefaultServings`, `PriceTier`, `Ingredients`, `Instructions`)
- `MatchedCount`: kuinka moni reseptin raaka-aineista löytyi käyttäjän syötteestä
- `TotalIngredientCount`: reseptin raaka-aineiden kokonaismäärä (näytetään muodossa `MatchedCount/TotalIngredientCount`, esim. `3/4`)
- `MatchedIngredients`: käyttäjän syötteeseen osuneet reseptin raaka-aineet
- `MissingIngredients`: reseptistä puuttuvat raaka-aineet

### `SavedMeal` (käyttäjän tallentama muokattu ateria)
- `Id`: yksilöllinen tunniste
- `SourceRecipeId`: valinnainen viite alkuperäiseen `Recipe`-tietueeseen (säilyttää yhteyden pohjareseptiin muuttamatta sitä)
- `Title`: käyttäjän muokkaama aterian nimi
- `Ingredients`: käyttäjän muokkaama aineslista
- `Servings`: käyttäjän valitsema annosmäärä
- `Notes`: käyttäjän oma muistiinpano / valmistusohje
- `CreatedAt` / `UpdatedAt`: aikaleimat

---

## 6. Alustava tekninen rakenne

- **`frontend/` — React + TypeScript + Vite**
  - Komponentti- ja yksikkötestit: **Vitest** (+ Testing Library).
  - Keskustelee backendin REST API:n kanssa paikallisesti (kehitysaikainen proxy Vite-konfiguraatiossa).
- **`backend/` — ASP.NET Core Web API (.NET 10 LTS)**
  - **`Endpoints/` (tai `Api/`):** HTTP-reitit ja syötteiden perusvalidointi.
  - **`Services/`:** HTTP-riippumaton palvelukerros (hakulogiikka, muokkaus- ja tallennuspalvelut). Tämä erottelu tekee saman logiikan kutsumisen helpoksi myös Moduulin 2 AI-agentille.
  - **`Data/`:** **Entity Framework Core + SQLite** sekä reseptipohjien alustusdata (seed).
- **`backend.Tests/` — xUnit-testiprojekti**
  - Palvelukerroksen yksikkötestit sekä SQLite-testitietokantaa käyttävät integraatiotestit.
- **Tuleva Azure-polku:**
  - Koska tietokantakerros toimii EF Coren päällä, paikallinen SQLite voidaan myöhemmin vaihtaa **Azure SQL Databaseen** tai **PostgreSQL:ään** vaihtamalla tietokantaprovider ja yhteysmerkkijono ilman sovelluslogiikan uudelleenkirjoittamista.

---

## 7. Epävarmat oletukset ja tarkentuvat kohdat

- **Raaka-aineiden osumasääntö (v1):** Käytetään kirjainkoosta riippumatonta osittaisosumaa (esim. syöte `"kana"` osuu ainekseen `"kanasuikaleet"`). Suomen kielen taivutusmuodot (esim. `"perunaa"` vs. `"peruna"`) ja synonyymit jäävät pääosin rajauksen ulkopuolelle v1:ssä (tarkemmin [F1-ingredient-search/spec.md](./features/F1-ingredient-search/spec.md)).
- **Tasatilanteiden järjestys:** Jos kahdella reseptillä on sama määrä osumia, järjestys ratkaistaan pienimmän puuttuvien ainesten määrän, hinnan (`Edullinen` ensin), valmistusajan ja nimen perusteella.
- **Kortin esitystapa:** Kortissa korostetaan selkeästi puuttuvat raaka-aineet ja osumasuhde (`MatchedCount/TotalIngredientCount`) sekä näytetään osuneet ainekset ja perustiedot ([F1-ingredient-search/spec.md](./features/F1-ingredient-search/spec.md)).
- **Seed-reseptit:** Alkuperäisaineisto (10–15 edullista suomenkielistä arkireseptiä) laaditaan niin, että `brief.md`:n testitapaukset (kolme esimerkkisyötettä) tuottavat mielekkäitä ja testattavia osumia.

---

## 8. Tila ja seuraava vaihe

- **Tehty:** Projektiohjeet ([AGENTS.md](../AGENTS.md)), kolme Skilliä (`.agents/skills/`), ominaisuudet `F1`–`F3` on toteutettu testivetoisesti (xUnit 21/21, Vitest 8/8), ja tulokset on kirjattu tiedostoon [learning-log.md](./learning-log.md).
- **Seuraavaksi:** Ominaisuuskohtainen ja koko sovelluksen katselmointi (`review-and-audit`) sekä käyttäjän selainkokeilu. Myöhempiä LLM-/RAG-vaiheita ei ole toteutettu.
