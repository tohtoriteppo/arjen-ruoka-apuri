# F1 — Raaka-ainehaku ja reseptikortit

- **Tila:** Toteutettu — odottaa katselmointia
- **Liittyvät AC-tunnisteet:** `AC-1`, `AC-2`, `AC-3`

## 1. Tavoite
Käyttäjä voi syöttää kaapista löytyvät raaka-aineet (yhden tai useampia) ja saa heti korttinäkymänä edullisia arkireseptejä järjestettynä osumien mukaan niin, että puuttuvat raaka-aineet näkyvät selkeästi.

---

## 2. Toiminta ja säännöt

### Syötteen käsittely
- Hakukenttänä on **yksi tekstikenttä**, johon käyttäjä syöttää mielivaltaisen määrän raaka-aineita **pilkulla (`,`) eroteltuna** (esim. `kana, pasta, kerma` tai `punainen linssi, tomaattimurska, sipuli`), jotta myös useampisanaiset raaka-aineet toimivat yksiselitteisesti.
- Frontend pilkkoo annetun tekstin pilkulla (`,`), poistaa kunkin osan alusta ja lopusta välilyönnit (`Trim`), hylkää tyhjät merkinnät, yhdistää samat hakutermit kirjainkoosta riippumatta ja lähettää siivotun listan backendille (`{ "ingredients": [...] }`).
- **Tyhjä syöte:** Jos pilkkomisen ja siivouksen jälkeen ei jää yhtään raaka-ainetta, käyttöliittymä ei lähetä hakupyyntöä vaan pyytää käyttäjää antamaan vähintään yhden raaka-aineen. Myös suora tyhjällä listalla tehty API-kutsu palauttaa `400 Bad Request` -virheen selkeällä viestillä.

### Osumalaskenta ja järjestys
- Tietokannasta haetaan kaikki `Recipe`-tietueet (alustettuna 10–15 edullista suomenkielistä arkireseptiä niin, että myös `brief.md`:n kolme esimerkkisyötettä tuottavat osuvat kärkiehdotukset).
- Yksittäinen annettu hakusana osuu reseptin raaka-aineeseen, jos sen nimi sisältää hakusanan kirjainkoosta riippumatta (osittaisosuma, esim. `"kana"` osuu ainekseen `"kanasuikaleet"`).
- Jokaiselle reseptille lasketaan:
  - `MatchedCount`: kuinka moni reseptin ainutlaatuisista raaka-aineista osui vähintään yhteen annettuun hakusanaan.
  - `TotalIngredientCount`: reseptin raaka-aineiden kokonaismäärä.
  - `MatchedIngredients`: osuneet raaka-aineet.
  - `MissingIngredients`: reseptistä puuttuvat raaka-aineet (`TotalIngredientCount - MatchedCount` kpl).
- Reseptit, joissa `MatchedCount == 0`, jätetään pois tuloslistasta.
- Osuneet reseptit järjestetään seuraavassa järjestyksessä:
  1. `MatchedCount` laskeva (eniten osuneita aineksia ensin),
  2. `MissingIngredients.Count` nouseva (vähiten puuttuvia aineksia ensin),
  3. `PriceTier` edullisempi ensin (`Edullinen` ennen `Keskihintainen`),
  4. `PrepMinutes` nouseva (nopeampi ensin),
  5. `Title` nouseva (aakkosjärjestys).

---

## 3. UI-tilat

- **Alkutila:** Yksi pilkulla erotettu tekstihakukenttä sekä ohjeellinen vihjeteksti (esim. *"Syötä raaka-aineet pilkulla eroteltuna, esim. kana, pasta, kerma"*).
- **Tyhjän syötteen huomautus:** Selkeä ilmoitus *"Lisää vähintään yksi raaka-aine hakua varten"* ilman palvelinkutsua.
- **Lataustila:** Hakupainike on hetkellisesti estetty ja näkyvissä on latausilmaisin.
- **Tuloskortit:** Jokainen kortti näyttää:
  - Reseptin nimen, valmistusajan (`PrepMinutes`) ja hintatason (`PriceTier`),
  - Osumatarkkuuden muodossa `MatchedCount/TotalIngredientCount` (esim. `3/4`),
  - Puuttuvat raaka-aineet selkeästi korostettuina (tai maininnan *"Kaikki tarvittavat ainekset löytyvät!"*, kun puuttuvia on 0),
  - Osuneet raaka-aineet ja reseptin perusohjeen,
  - Toimintopainikkeen *"Muokkaa ateriaehdotusta"* (`F2`).
- **Osumaton tila ("ei osumia"):** Jos yksikään resepti ei sisällä mitään annetuista raaka-aineista, näytetään ystävällinen tyhjä tila ja kehotus kokeilla muita tai vähemmän hakusanoja.
- **Virhetila:** Jos backend ei vastaa tai palauttaa virheen, näytetään selkeä suomenkielinen virheilmoitus ilman teknisiä pinojälkiä.

---

## 4. Tiedot ja rajapinnat

### Palvelukerros (`Services/`, HTTP-riippumaton)
- `IRecipeSearchService`
  - `Task<IReadOnlyList<RecipeMatchResult>> SearchByIngredientsAsync(IReadOnlyList<string> ingredients, CancellationToken ct = default)`
  - Jos siivottu aineslista on tyhjä, heittää `ArgumentException` (tai palauttaa määritellyn validointivirheen), jonka endpoint kääntää `400 Bad Request` -vastaukseksi.

### HTTP-rajapinta (`Endpoints/`)
- **`POST /api/recipes/search`**
  - Pyyntö: `{ "ingredients": ["kana", "pasta", "kerma"] }`
  - `200 OK`: `{ "results": [ { "recipeId": 1, "title": "...", "prepMinutes": 20, "defaultServings": 4, "priceTier": "Edullinen", "instructions": "...", "matchedCount": 3, "totalIngredientCount": 4, "matchedIngredients": [...], "missingIngredients": [...] } ] }`
  - `400 Bad Request`: kun `ingredients` puuttuu tai on siivouksen jälkeen tyhjä.

---

## 5. Rajaukset
- Ei synonyymisanakirjaa, laajaa taivutusanalyysiä tai LLM-pohjaista hakua v1:ssä.
- Ei ostoslistan luontia puuttuvista aineksista eikä kauppakohtaisia eurohintoja.
- Ei ravitsemusneuvontaa tai allergiaturvallisuuden lupauksia.

---

## 6. Hyväksymiskriteerit ja tarkistusmenetelmät

| Tunniste | Lupaus | Tarkistusmenetelmä |
| --- | --- | --- |
| **AC-1** | Raaka-ainehaku hyväksyy mielivaltaisen määrän raaka-aineita (1 tai useampia) ja järjestää reseptikortit parhaiten osuvat ensin; `brief.md`:n kolmella esimerkkisyötteellä kärkiehdotus käyttää annettuja aineksia, ja lisäainekset tarkentavat tuloksia. | xUnit-yksikkö- ja integraatiotestit `RecipeSearchService`:lle (1 aines, 3 esimerkkisyötettä, lisäaineksen tarkennus) + selainkokeilu. |
| **AC-2** | Jokainen hakutuloskortti näyttää osumatarkkuuden (esim. `3/4`) ja luettelon reseptistä puuttuvista raaka-aineista silloin, kun käyttäjä ei ole syöttänyt kaikkia reseptin aineksia. | xUnit-testi osumalaskennalle + Vitest-komponenttitesti reseptikortille + selainkokeilu. |
| **AC-3** | Tyhjä raaka-ainesyöte pyytää käyttäjää täydentämään vähintään yhden raaka-aineen ilman hakukutsua; osumaton haku näyttää selkeän "ei osumia" -tilan ilman sovellusvirhettä. | xUnit-validointitesti tyhjälle ja osumattomalle syötteelle + Vitest-komponenttitesti + selainkokeilu. |
