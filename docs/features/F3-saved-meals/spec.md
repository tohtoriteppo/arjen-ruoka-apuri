# F3 — Tallennettujen aterioiden hallinta

- **Tila:** Toteutettu — odottaa katselmointia
- **Liittyvät AC-tunnisteet:** `AC-5`, `AC-6`

## 1. Tavoite
Käyttäjä voi tallentaa muokkaamansa ateriat paikalliseen SQLite-tietokantaan, palata niihin myöhemmin sivun päivityksen ja palvelimen uudelleenkäynnistyksen jälkeen sekä muokata tai poistaa niitä.

---

## 2. Toiminta ja säännöt

- **Tallennus (`Create`):** Kun käyttäjä tallentaa uuden muokatun aterian (`F2`), backend validoi tiedot ja tallentaa uuden `SavedMeal`-tietueen SQLite-tietokantaan aikaleimoilla (`CreatedAt`, `UpdatedAt`).
- **Listaus (`Read`):** Käyttöliittymä lataa tallennetut ateriat käynnistyessään (`GET /api/meals`). Ateriat näytetään uusin päivitetty ensin (`UpdatedAt` laskeva).
- **Päivitys (`Update`):** Käyttäjä voi avata tallennetun aterian muokkausnäkymään (`F2`), muokata sen nimeä, aineksia, annosmäärää tai muistiinpanoa ja tallentaa muutokset (`PUT /api/meals/{id}`). Jos `id`:tä ei löydy, palautetaan `404 Not Found`.
- **Poisto (`Delete`):** Käyttäjä voi poistaa tallennetun aterian (`DELETE /api/meals/{id}`). Poiston jälkeen ateria katoaa listasta eikä palaa sivun päivityksen jälkeen. Jos `id`:tä ei löydy, palautetaan `404 Not Found`.
- **Pysyvyys:** Kaikki muutokset kirjoitetaan suoraan paikalliseen SQLite-tietokantatiedostoon, joten tiedot säilyvät selainpäivityksen ja backend-prosessin uudelleenkäynnistyksen yli.

---

## 3. UI-tilat

- **Lataustila:** Näyttää kevyen latausviestin tallennettuja aterioita haettaessa.
- **Tyhjä tila:** Jos tallennettuja aterioita ei ole, näytetään selkeä viesti *"Et ole vielä tallentanut omia aterioita"*.
- **Lista tallennetuista aterioista:** Kussakin kortissa/rivissä näkyy:
  - Aterian nimi, annosmäärä ja tallennus-/päivitysaika,
  - Aineslista ja käyttäjän muistiinpano/ohje,
  - Painikkeet *"Muokkaa"* ja *"Poista"*.
- **Virhetila:** Jos tallennus, päivitys, listaus tai poisto epäonnistuu, näytetään selkeä suomenkielinen virheviesti ilman että UI jää jumiin.

---

## 4. Tiedot ja rajapinnat

### Palvelukerros (`Services/`, HTTP-riippumaton)
- `ISavedMealService`
  - `Task<IReadOnlyList<SavedMealDto>> GetAllAsync(CancellationToken ct = default)`
  - `Task<SavedMealDto?> GetByIdAsync(int id, CancellationToken ct = default)`
  - `Task<SavedMealDto> CreateAsync(SaveMealRequest request, CancellationToken ct = default)`
  - `Task<SavedMealDto?> UpdateAsync(int id, SaveMealRequest request, CancellationToken ct = default)`
  - `Task<bool> DeleteAsync(int id, CancellationToken ct = default)`

### HTTP-rajapinta (`Endpoints/`)
- **`GET /api/meals`** → `200 OK` (lista `SavedMealDto`-olioita)
- **`POST /api/meals`** → `201 Created` (luotu `SavedMealDto` + `Location`-otsake) tai `400 Bad Request` (validointivirhe)
- **`PUT /api/meals/{id}`** → `200 OK` (päivitetty `SavedMealDto`), `400 Bad Request` (validointivirhe) tai `404 Not Found`
- **`DELETE /api/meals/{id}`** → `204 No Content` tai `404 Not Found`

### Tietokanta (`Data/`)
- Taulu `SavedMeals` (EF Core + SQLite): `Id`, `SourceRecipeId` (nullable FK / viite), `Title`, `IngredientsJson` (tai erillinen ainesrakenne), `Servings`, `Notes`, `CreatedAt`, `UpdatedAt`.

---

## 5. Rajaukset
- Yhden paikallisen käyttäjän kanta; ei käyttäjätilejä, kirjautumista tai käyttöoikeuseristystä v1:ssä.
- Ei pilvisynkronointia eikä jaettuja listoja.

---

## 6. Hyväksymiskriteerit ja tarkistusmenetelmät

| Tunniste | Lupaus | Tarkistusmenetelmä |
| --- | --- | --- |
| **AC-5** | Tallennettu muokattu ateria säilyy paikallisessa tietokannassa ja näkyy tallennettujen aterioiden listassa selaimen sivupäivityksen ja palvelimen uudelleenkäynnistyksen jälkeenkin. | xUnit-integraatiotesti erillisellä SQLite-testitiedostolla (luo ateria yhdellä `DbContext`/palveluinstanssilla, lue uudella instanssilla) + selainkokeilu päivityksellä ja palvelimen uudelleenkäynnistyksellä. |
| **AC-6** | Käyttäjä voi muokata jo tallennettua ateriaa ja poistaa tallennetun aterian tietokannasta niin, että muutos tai poisto säilyy sivun päivityksen yli. | xUnit-integraatiotesti `UpdateAsync`- ja `DeleteAsync`-toiminnoille sekä `404`-virhetapauksille + selainkokeilu. |
