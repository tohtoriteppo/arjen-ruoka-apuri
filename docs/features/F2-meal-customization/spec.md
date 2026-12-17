# F2 — Ateriaehdotuksen muokkaaminen

- **Tila:** Toteutettu — odottaa katselmointia
- **Liittyvät AC-tunnisteet:** `AC-4`

## 1. Tavoite
Käyttäjä voi muokata valitsemaansa reseptiehdotusta omaan arkeensa ja kaappinsa tilanteeseen sopivaksi (nimi, aineslista, annosmäärä, oma muistiinpano/ohje) ennen tallentamista, ilman että alkuperäinen reseptipohja muuttuu.

---

## 2. Toiminta ja säännöt

- Kun käyttäjä klikkaa reseptikortissa *"Muokkaa ateriaehdotusta"* (`F1`), käyttöliittymä avaa muokkausnäkymän esitäytettynä valitun reseptin tiedoilla:
  - `SourceRecipeId`: valitun reseptin `Id`
  - `Title`: reseptin nimi (muokattavissa)
  - `Ingredients`: reseptin ainekset listana (käyttäjä voi lisätä uuden rivin, poistaa rivin tai muokata olemassa olevaa riviä)
  - `Servings`: reseptin `DefaultServings` (muokattavissa)
  - `Notes`: reseptin valmistusohje pohjana (muokattavissa käyttäjän omaksi muistiinpanoksi/ohjeeksi)
- Käyttäjä voi myös halutessaan palauttaa luonnoksen pohjareseptin tietoihin tai peruuttaa muokkauksen.
- **Validointi ennen tallennusta (sekä UI:ssa että backendissä):**
  - `Title` on pakollinen (ei saa olla tyhjä tai pelkkää välilyöntiä).
  - `Ingredients` sisältää vähintään yhden ei-tyhjän aineksen (tyhjät rivit siivotaan tai niistä huomautetaan).
  - `Servings` on kokonaisluku väliltä `1–20`.
- **Pohjareseptin muuttumattomuus:** Tallennus luo tai päivittää vain `SavedMeal`-tietuetta (`F3`); `Recipes`-taulun reseptipohjaan ei kosketa missään tilanteessa.

---

## 3. UI-tilat

- **Ei valittua ateriaa:** Muokkauslomake on piilossa tai näyttää kevyen ohjeen valita reseptikortti hakutuloksista (tai muokattava tallennettu ateria `F3`:sta).
- **Muokkauslomake:** Kentät nimelle, annosmäärälle, muokattavalle aineslistalle (rivikohtainen tekstikenttä + Poista-painike + *"Lisää aines"*) ja muistiinpanolle/ohjeelle, sekä painikkeet *"Tallenna ateria"* ja *"Peruuta"*.
- **Validointivirhetila:** Kenttäkohtainen selkeä huomautus (esim. tyhjä nimi, tyhjä aineslista tai virheellinen annosmäärä).
- **Tallennustila:** Tallennuspainike estettynä pyynnön ajan; onnistumisen jälkeen vahvistusviesti ja päivitys tallennettujen aterioiden listaan (`F3`).

---

## 4. Tiedot ja rajapinnat

- **Frontendin luonnosmalli (`MealDraft`):**
  - `id?: number` (`undefined`, kun muokataan uutta reseptiehdotusta; asetettu, kun muokataan jo tallennettua `SavedMeal`-ateriaa)
  - `sourceRecipeId?: number`
  - `title: string`
  - `ingredients: string[]`
  - `servings: number`
  - `notes: string`
- **Yhteys backendiin:**
  - Uuden muokatun aterian tallennus käyttää `F3`:n reittiä `POST /api/meals`.
  - Olemassa olevan tallennetun aterian muokkaus käyttää `F3`:n reittiä `PUT /api/meals/{id}`.
  - Tarvittaessa yksittäisen pohjareseptin haku voidaan tarjota reitillä `GET /api/recipes/{id}` (`200 OK` / `404 Not Found`).

---

## 5. Rajaukset
- Annosmäärän muutos ei v1:ssä skaalaa ainesmääriä (grammoja/desilitroja) automaattisesti.
- Alkuperäisiä seed-reseptejä ei voi lisätä, muokata tai poistaa käyttöliittymästä v1:ssä.

---

## 6. Hyväksymiskriteerit ja tarkistusmenetelmät

| Tunniste | Lupaus | Tarkistusmenetelmä |
| --- | --- | --- |
| **AC-4** | Käyttäjä voi muokata valitsemansa ateriaehdotuksen nimeä, aineslistaa, annosmäärää ja muistiinpanoa/ohjetta ilman, että tietokannan alkuperäinen reseptipohja muuttuu. | xUnit-testi (tallennetaan muokattu ateria annetulla `SourceRecipeId`:llä ja varmistetaan sekä muokatut arvot että alkuperäisen `Recipe`-tietueen muuttumattomuus) + Vitest-lomaketesti / selainkokeilu. |
