---
name: test-driven-development
description: >-
  Use this skill when implementing any approved feature or bug fix in backend or frontend code.
  Enforces writing a failing test first (RED), observing a real failure caused by missing behavior,
  implementing the minimal code to pass (GREEN), refactoring safely, and logging results.
---

# Test-Driven Development (TDD)

Ohjaa testivetoista toteutusta Arjen ruoka-apuri -projektissa.

## Ehdottomat säännöt

1. **Lue määrittely ensin:** Varmista, että toteutettava `AC`-tunniste kuuluu käyttäjän hyväksymään `docs/features/<id>/spec.md`-määrittelyyn.
2. **RED ennen toteutusta:**
   - Kirjoita testi yhdelle toteuttamattomalle hyväksymiskriteerille tai sen osalle ennen tuotantokoodin kirjoittamista.
   - Testin on varmistettava todellinen toiminta ja sisältö (ei pelkästään "tulos ei ole null/tyhjä").
   - Aja testi ja varmista aito epäonnistuminen, joka johtuu **puuttuvasta tai väärästä toiminnosta**.
   - Erota ympäristö- tai käännösvirhe (puuttuva paketti, rikkinäinen konfiguraatio) aidosta RED-tuloksesta.
3. **GREEN — pienin toimiva toteutus:**
   - Toteuta vain sen verran koodia kuin hyväksytty määrittely ja testi vaativat; älä laajenna v1:n ulkopuolelle.
   - Aja sama testi uudelleen ja varmista GREEN-tulos muuttamatta testin vaatimusta tai tarkoitusta.
   - **Testien heikentäminen on kielletty:** älä poista väitteitä (`Assert`/`expect`) tai muuta odotusta löysemmäksi saadaksesi testin vihreäksi.
4. **REFACTOR:**
   - Siisti koodia (poista toisto, selkeytä vastuunjakoa `Endpoints/` → `Services/` → `Data/`) ja aja testit uudelleen varmistaen vihreä tulos.
5. **Regressiot ja kirjaaminen:**
   - Ominaisuuden valmistuttua aja kohdennetut testit ja vaikutuksiin sopivat regressiotestit.
   - Kirjaa ajetut testikomennot, tulokset, `AC`-kytkennät ja tarkistamatta jääneet asiat tiedostoon `docs/learning-log.md` (säilyttäen aiemmat merkinnät).

## Käytännön muistilista

- Pidä `Services/`-kerroksen testit nopeina ja HTTP-riippumattomina (xUnit + muisti-/testi-SQLite).
- Testaa API-reitit ja SQLite-pysyvyys erillisellä testitietokannalla, älä tuotanto-/kehityskannan tiedostolla.
- Testaa frontendin tilat (tyhjä syöte, tulokset, puuttuvat ainekset, virhetila) Vitestillä ja viimeistele kokonainen käyttäjäpolku selainkokeilulla.
