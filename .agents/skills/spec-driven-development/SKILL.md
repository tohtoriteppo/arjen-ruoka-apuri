---
name: spec-driven-development
description: >-
  Use this skill when planning, creating, updating, or checking product and feature specifications
  in docs/spec.md, docs/features/README.md, and docs/features/<id>/spec.md, or when reviewing
  scope boundaries and unique AC identifiers before implementation.
---

# Spec-Driven Development (SDD)

Ohjaa määrittelylähtöistä kehitystä Arjen ruoka-apuri -projektissa.

## Periaatteet

1. **Yleiskuva vs. ominaisuusmäärittelyt:**
   - Pidä `docs/spec.md` sovelluksen yleiskuvana, vaiherajauksina (v1 / ei v1:ssä / myöhemmät vaiheet) ja linkkihakemistona.
   - Kirjaa kunkin ominaisuuden yksityiskohdat omaan tiedostoon `docs/features/<id>/spec.md` käyttäen pohjaa [feature-spec-template.md](./resources/feature-spec-template.md).
   - Pidä `docs/features/README.md` ajan tasalla linkittäen kaikki ominaisuudet ja projektin kaikki `AC`-tunnisteet.
2. **Yksilölliset AC-tunnisteet:**
   - Jokaisella hyväksymiskriteerillä on koko projektissa yksilöllinen tunniste (`AC-1`, `AC-2`, ...) ja nimetty tarkistusmenetelmä (esim. xUnit-testi, Vitest-testi, selainkokeilu).
   - Tarkista `docs/features/README.md`:stä vapaa AC-numero ennen uuden luomista.
   - Kuvaa käyttäjän kannalta merkitykselliset lupaukset AC-kriteereinä; älä tee jokaisesta teknisestä yksityiskohdasta omaa AC-tunnistetta.
3. **Rajauksen suojelu ja hyväksyntä:**
   - Ennen sovelluskoodin kirjoittamista ominaisuusmäärittelyn on oltava käyttäjän hyväksymä.
   - Jos toteutuksen aikana ilmenee tarve muuttaa hyväksymiskriteerejä, rajapintaa tai v1-rajausta, pysähdy, kuvaa muutos ja pyydä käyttäjän hyväksyntä ennen muutoksen toteuttamista.
   - Älä luo kuvitteellisia tiedostopolkuja tai väitä suunniteltuja ominaisuuksia valmiiksi.

## Työvaiheet

1. Lue `AGENTS.md`, `docs/brief.md`, `docs/spec.md` ja `docs/features/README.md`.
2. Uutta ominaisuutta määriteltäessä luo tai päivitä `docs/features/<id>/spec.md` mallipohjan [feature-spec-template.md](./resources/feature-spec-template.md) avulla:
   - Tavoite ja käyttäjäarvo
   - Toimintasäännöt ja reunatapaukset
   - UI-tilat (alkutila, tyhjä tila, lataus, tulos, virhe)
   - Tiedot ja rajapinnat (`Services/` ja `Endpoints/`)
   - Rajaukset (mitä ei kuulu tähän ominaisuuteen)
   - Yksilölliset AC-tunnisteet ja tarkistusmenetelmät
3. Päivitä `docs/features/README.md` ja varmista linkkien toimivuus `docs/spec.md`:stä.
4. Esitä määrittely käyttäjän hyväksyttäväksi ennen koodin toteutusta.
