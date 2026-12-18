# F4 — Keskusteleva arkiruoka- ja korvausehdottaja (AI-agentti)

- **Tila:** Toteutettu ja katselmoitu (`0 €` offline-/valemallitasolla; oikea malliajo odottaa)
- **Liittyvät AC-tunnisteet:** `AC-8`, `AC-9`, `AC-10`, `AC-11`

## 1. Tavoite

Auttaa kiireistä kotikokkia kysymään vapaamuotoisesti suomeksi, mitä edullista arkiruokaa kaapista löytyvistä aineksista voisi valmistaa (esim. *"Kaapissa on perunoita, kanaa ja vähän kermaa, aikaa max 25 min — mitä tekisin, mieluiten jotain muuta kuin viimeksi tallentamani pasta?"*), ja saada tietokantaan pohjautuvan ehdotuksen korvausvinkkeineen.

### Tehtävänjako: agentti vs. tavallinen koodi
- **AI-agentin tehtävä:**
  - Tulkita vapaamuotoinen suomenkielinen pyyntö (ml. taivutusmuodot, kuten *"perunoita"* → `"peruna"`, ja aika- tai toiverajat).
  - Päättää, mitä lukevia työkaluja kutsua ja millä parametreilla (tarvittaessa useamman haun tai omien tallennettujen aterioiden tarkistuksen).
  - Perustella 1–2 sopivinta tietokannan reseptiä ja ehdottaa käytännöllisiä korvauksia 1–2 puuttuvalle ainekselle tai esittää tarkennuskysymyksen, jos osumia ei löydy.
- **Tavallisen koodin vastuu:**
  - Varsinainen reseptihaku, osumatarkkuuden (`MatchedCount/TotalIngredientCount`) laskenta ja tulosten järjestys ([RecipeSearchService.cs](../../../backend/Services/RecipeSearchService.cs)).
  - Tallennettujen aterioiden luku, validointi ja pysyvä tallennus ([SavedMealService.cs](../../../backend/Services/SavedMealService.cs)).
  - Syötevalidointi, työkaluparametrien tarkistus, silmukkarajojen (`4` mallikierrosta, `6` työkalusuoritusta, `20 s` aikaraja) valvonta ja tietokantakyselyt.

---

## 2. Toiminta ja säännöt

### Syötteet
- **Käyttäjän viesti:** Pakollinen tekstisyöte, siivouksen (`Trim`) jälkeen ei-tyhjä ja enintään `1000` merkkiä.
- **Keskusteluhistoria:** Valinnainen, rajattu enintään `10` viimeisimpään keskusteluvuoroon (säilytetään istuntokohtaisesti muistissa tai lähetetään pyynnössä; ei pysyvää chat-arkistointia tietokantaan).

### Lukevat työkalut ensin
1. **`search_recipes` (ensimmäinen toteutettava työkalu, `tool-contract`-askel):**
   - **Parametrit:** `ingredients` (`string[]`, 1–20 siivottua raaka-ainetermiä).
   - **Palvelukutsu:** [IRecipeSearchService.SearchByIngredientsAsync](../../../backend/Services/IRecipeSearchService.cs).
   - **Palautus:** Jäsennelty lista osuneista `RecipeMatchResult`-tietueista (`recipeId`, `title`, `prepMinutes`, `defaultServings`, `priceTier`, `matchedCount`, `totalIngredientCount`, `matchedIngredients`, `missingIngredients`, `instructions`) tai tyhjä lista, jos osumia ei ole. Virheellinen syöte palautuu mallille jäsenneltynä `{ "error": "..." }` -tuloksena.
2. **`list_saved_meals` (toinen lukeva työkalu toistojen välttämiseen ja omien aterioiden tarkistukseen):**
   - **Parametrit:** ei pakollisia parametreja (valinnainen `limit`, oletus esim. `20`, väli `1–50`).
   - **Palvelukutsu:** [ISavedMealService.GetAllAsync](../../../backend/Services/ISavedMealService.cs).
   - **Palautus:** Lista käyttäjän tallentamista `SavedMealDto`-aterioista.

### Sallitut vaikutukset ja tietorajat
- **Vain lukeminen:** Agentilla on pääsy vain lukeviin työkaluihin paikallisen SQLite-tietokannan `Recipes`- ja `SavedMeals`-tauluihin `Services/`-kerroksen kautta.
- **Ei kirjoitusta eikä haitallisia sivuvaikutuksia:** Agentti ei luo, muokkaa eikä poista tietueita tietokannasta, eikä tee ulkoisia verkkokutsuja muualle kuin erikseen hyväksyttyyn kielimallirajapintaan (oikeat malliajot vaativat aina käyttäjän erillisen avain-, aineisto- ja kululuvan).
- **Käyttöoikeusraja:** Paikallinen yhden käyttäjän sovellus (ei käyttäjätilejä tai keksittyä tunnistautumista). Agentilla ei ole pääsyä tiedostojärjestelmään, komentoriville tai tietokannan suoraan SQL-ajoon.

### Pysähtymisehdot (erilliset rajat)
Silmukka katkeaa välittömästi ensimmäisenä täyttyvään ehtoon:
- **Mallikierrosraja:** Enintään `4` mallikutsua per pyyntö (`MaxModelTurns = 4`).
- **Työkalusuoritusraja:** Enintään `6` työkalusuoritusta per pyyntö (`MaxToolCalls = 6`), laskettuna yksittäisistä suorituksista myös silloin, kun yksi mallivastaus pyytää useita työkaluja samalla kierroksella.
- **Aikaraja:** Enintään `20` sekuntia per pyyntö (`TimeoutSeconds = 20`, `CancellationTokenSource`); aikarajan täytyttyä uusia työkaluja tai mallikutsuja ei käynnistetä.
- **Valmis vastaus:** Pysähtyy heti, kun malli tuottaa lopullisen vastauksen tai tarkennuskysymyksen ilman uutta työkalupyyntöä.

### Lokitus ja läpinäkyvyys
Jokaisesta agenttiajosta muodostetaan rakenteinen ajoloki ja metatieto:
- `RunId`: yksilöllinen ajotunniste.
- `Mode`: `llm`, `mock` tai `offline` (erottaa valemallin/sääntöpohjaisen ajon oikeasta malliajosta).
- `Model`: käytetyn mallin nimi tai `none`.
- `ToolsUsed`: kutsuttujen työkalujen nimet suoritusjärjestyksessä.
- `ModelTurns` / `ToolCalls`: toteutuneet määrät.
- `StopReason`: `completed`, `max_model_turns`, `max_tool_calls`, `timeout`, `validation_error` tai `error`.
- **Salaisuuksien suojaus:** Lokiin ei koskaan kirjoiteta API-avaimia eikä käyttäjän yksityisiä ympäristömuuttujia.

---

## 3. UI- ja rajapintatilat

- **Alkutila:** Keskustelualue ohjeellisella esimerkkikysymyksellä (*"Kerro mitä aineksia kaapistasi löytyy ja paljonko sinulla on aikaa"*).
- **Lataustila:** Lähetyspainike estettynä ja selkeä merkintä käsittelystä.
- **Onnistunut ehdotus:** Näyttää agentin vastauksen, viitatut tietokannan reseptit (`RecipeId`-tarkistettuna), käytetyt työkalut sekä ajotilan (`llm` / `offline` / `mock`).
- **Osumaton / tarkennustila:** Selkeä ehdotus kokeilla muita perusaineksia tai tarkennuskysymys ilman sovellusvirhettä.
- **Virhe- ja aikakatkaisutila:** Selkeä suomenkielinen ilmoitus (esim. aikakatkaisu tai mallipalvelun virhe) ilman pinojälkiä tai sisäisiä salaisuuksia.

---

## 4. Tiedot ja rajapinnat

- **Sijainti (`.NET 10`):** `backend/Agent/` (kutsuu suoraan [IRecipeSearchService](../../../backend/Services/IRecipeSearchService.cs)- ja [ISavedMealService](../../../backend/Services/ISavedMealService.cs)-palveluita; yksikkö- ja integraatiotestit `backend.Tests/`).
- **Tuleva HTTP-reitti (`agent-loop`-askeleessa):** `POST /api/agent/chat`
  - Pyyntö: `{ "message": "...", "history": [...] }`
  - `200 OK`: `{ "runId": "...", "reply": "...", "mode": "...", "stopReason": "...", "toolsUsed": [...], "referencedRecipeIds": [...] }`
  - `400 Bad Request`: kun `message` puuttuu, on tyhjä tai ylittää `1000` merkkiä.
- **Sovellusagentin runtime-Skill (`delegation`-askeleessa):** `backend/Agent/Skills/*.md` (ladataan eksplisiittisesti agentin järjestelmäpromptiin).

---

## 5. Rajaukset

- Ei tietokantaan kirjoittavia työkaluja tässä ominaisuudessa (`F4`) — aterian tallennus tehdään yhä käyttäjän vahvistamilla `F2`/`F3`-toiminnoilla.
- Ei ostoslistojen luontia tai kauppakohtaisia hintoja.
- Ei ravitsemusneuvontaa (kalorit, makrot, terveysväittämät) eikä allergiaturvallisuuden lupauksia.
- Ei omaa RAG-aineistoa (tulee Moduulissa 3) eikä käyttäjätilejä.

---

## 6. Hyväksymiskriteerit ja tarkistusmenetelmät

| Tunniste | Lupaus | Tarkistusmenetelmä |
| --- | --- | --- |
| **AC-8** | Lukeva työkalu `search_recipes` kuvaa nimensä, käyttöohjeensa ja JSON-parametriskeemansa, validoi syötteen ja kutsuu `IRecipeSearchService`-palvelua palauttaen aidot SQLite-tulokset, tyhjän tuloksen tai jäsennellyn virheen ilman mallikutsua. | xUnit-yksikkö- ja integraatiotestit työkalukääreelle ilman kielimallia (kelvollinen, virheellinen ja osumaton syöte). |
| **AC-9** | Agenttisilmukka valvoo erikseen mallikierrosrajaa (`≤ 4`), työkalusuoritusrajaa (`≤ 6`, myös samalla kierroksella pyydetyt useat työkalut) ja kokonaisaikarajaa (`≤ 20 s`) pysäyttäen uudet suoritukset rajan täyttyessä, ja kirjaa jokaiseen ajoon `RunId`, `Mode`, `ToolsUsed` ja `StopReason` ilman salaisuuksia. | xUnit-testit valemallilla (`FakeLlmClient`: jatkuvat työkalupyynnöt, useat kutsut kierroksella, tyhjät kierrokset ja aikarajan ylittävä viive). |
| **AC-10** | Agentti ei muuta `Recipes`- tai `SavedMeals`-tauluja ajon aikana, sen palauttamat reseptiviitteet (`ReferencedRecipeIds`) vastaavat vain työkalujen todellisuudessa palauttamia `RecipeId`-arvoja, eikä vastaus sisällä ravitsemus- tai allergialupauksia. | xUnit-integraatiotesti SQLite-kannalla (taulujen tilavertailu ennen/jälkeen, työkalun palauttama `RecipeId`-joukko vs. `ReferencedRecipeIds` ja kieltosanatarkistus) + katselmointi. |
| **AC-11** | Sovellusagentin runtime-Skill (`backend/Agent/Skills/*.md`) latautuu eksplisiittisellä lataajalla mallin järjestelmäkontekstiin, ja sen vaikutus samoihin onnistumis-, virhe- ja epäselvyystapauksiin on testattu eristetyllä testidatalla. | xUnit-testi Skill-lataajalle (todellinen Markdown-sisältö järjestelmäpromptissa) + dokumentoitu vertailu tiedostoon [learning-log.md](../../learning-log.md) (erottaen valemalli ja hyväksytty oikea malliajo). |
