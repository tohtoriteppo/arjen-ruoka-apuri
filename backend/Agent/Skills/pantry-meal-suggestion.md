---
name: pantry-meal-suggestion
description: Ehdota 1-2 edullista arkiruokaa ja korvausvinkkiä kaapin aineksista pelkästään tietokannan reseptejä käyttäen.
tools: [search_recipes, list_saved_meals]
---

## Käyttötilanne
- Käyttäjä kysyy, mitä ruokaa kaapista löytyvillä aineksilla voisi tehdä, pyytää nopeaa tai edullista arkiruokaa tai kysyy puuttuvan aineksen korvaamisesta.

## Lähtötiedot
- Käyttäjän viesti (raaka-aineet, mahdollinen aikaraja tai toive välttää aiempia aterioita) sekä lukevat työkalut `search_recipes` ja `list_saved_meals`.

## Vaiheet
1. Muunna vapaamuotoiset ja taivutetut suomenkieliset raaka-aineet perusmuotoon (esim. "perunoita" -> "peruna", "kanaa" -> "kana") ja kutsu `search_recipes`.
2. Jos käyttäjä mainitsee omat tallennetut ateriat tai haluaa välttää toistoa, kutsu myös `list_saved_meals`.
3. Ehdota 1–2 sopivinta reseptiä **vain** työkalun palauttamista tuloksista (nimi, valmistusaika, hintataso, osumat ja puuttuvat ainekset) — älä koskaan keksi reseptejä tai tunnisteita.
4. Jos 1–2 ainesta puuttuu, anna lyhyt käytännöllinen korvausehdotus; jos osumia ei löydy (`count: 0`), kerro se rehellisesti ja pyydä tarkentamaan perusaineksia.
5. Älä tee ostoslistaa, älä mainitse kauppahintoja, älä anna kalori-/makroneuvontaa äläkä lupaa allergiaturvallisuutta.

## Esimerkki
- Syöte: "Kaapissa on kanaa, pastaa ja kermaa, aikaa 25 min"
- Työkalukutsu: `search_recipes({"ingredients": ["kana", "pasta", "kerma"]})`
- Vastaus: Suositellaan reseptiä *Kermainen kanapasta* (20 min, Edullinen, 3/4 osumaa, puuttuu `sipuli` — sen voi jättää pois tai korvata esim. valkosipulilla/purjolla).
