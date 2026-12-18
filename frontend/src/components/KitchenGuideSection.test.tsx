import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { KitchenGuideSection } from './KitchenGuideSection';
import * as ragApi from '../api/ragApi';

describe('KitchenGuideSection', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('shows validation prompt on empty question without calling API', async () => {
    const user = userEvent.setup();
    const askSpy = vi.spyOn(ragApi, 'askKitchenGuide');

    render(<KitchenGuideSection />);

    await user.click(screen.getByRole('button', { name: /kysy oppaista/i }));

    expect(await screen.findByText(/kirjoita kysymys ennen hakua/i)).toBeInTheDocument();
    expect(askSpy).not.toHaveBeenCalled();
  });

  it('displays grounded answer with cited source details', async () => {
    const user = userEvent.setup();
    vi.spyOn(ragApi, 'askKitchenGuide').mockResolvedValue({
      question: 'Millä voin korvata 2 dl ruokakermaa?',
      answer: '2 dl ruokakermaa voi korvata 1,5 dl:lla maitoa ja 1 rkl vehnäjauhoja [1].',
      grounded: true,
      mode: 'gemini',
      model: 'gemini-3.5-flash-lite',
      invalidCitations: [],
      sources: [
        {
          number: 1,
          chunkId: 'havikki-ja-korvausopas.md#1',
          document: 'havikki-ja-korvausopas.md',
          title: 'Kotikokin hävikki- ja korvausopas > Maitotuotteiden ja ruokakerman korvaaminen',
          score: 0.8424,
          text: '2 dl ruokakermaa voi korvata arkikastikkeessa 1,5 dl:lla maitoa ja 1 rkl vehnäjauhoja.',
          cited: true,
        },
      ],
    });

    render(<KitchenGuideSection />);

    await user.type(
      screen.getByRole('textbox', { name: /kysymys kotikokkioppaista/i }),
      'Millä voin korvata 2 dl ruokakermaa?',
    );
    await user.click(screen.getByRole('button', { name: /kysy oppaista/i }));

    expect(
      await screen.findByText(/2 dl ruokakermaa voi korvata 1,5 dl:lla maitoa/i),
    ).toBeInTheDocument();
    expect(screen.getByText('Viitattu')).toBeInTheDocument();
    expect(screen.getByText(/havikki-ja-korvausopas\.md/i)).toBeInTheDocument();
    expect(screen.getByText(/0\.84/)).toBeInTheDocument();
    expect(
      screen.getByText(/2 dl ruokakermaa voi korvata arkikastikkeessa/i),
    ).toBeInTheDocument();
  });

  it('displays not-found state when grounded is false even with candidate chunks', async () => {
    const user = userEvent.setup();
    vi.spyOn(ragApi, 'askKitchenGuide').mockResolvedValue({
      question: 'Mitä tuote maksaa lähikaupassa?',
      answer: 'En löytänyt vastausta hyväksytyistä kotikokkioppaista.',
      grounded: false,
      mode: 'gemini',
      model: 'gemini-3.5-flash-lite',
      invalidCitations: [],
      sources: [
        {
          number: 1,
          chunkId: 'havikki-ja-korvausopas.md#1',
          document: 'havikki-ja-korvausopas.md',
          title: 'Kotikokin hävikki- ja korvausopas > Maitotuotteiden ja ruokakerman korvaaminen',
          score: 0.7323,
          text: 'Katkelma ruokakerman korvaamisesta ilman kysyttyä tietoa.',
          cited: false,
        },
      ],
    });

    render(<KitchenGuideSection />);

    await user.type(
      screen.getByRole('textbox', { name: /kysymys kotikokkioppaista/i }),
      'Mitä tuote maksaa lähikaupassa?',
    );
    await user.click(screen.getByRole('button', { name: /kysy oppaista/i }));

    expect(await screen.findByText(/ei vastausta lähdeoppaista/i)).toBeInTheDocument();
    expect(
      screen.getByText(/tarkistetut katkelmat eivät sisältäneet kysyttyä tietoa/i),
    ).toBeInTheDocument();
  });

  it('displays friendly error message when API rejects', async () => {
    const user = userEvent.setup();
    vi.spyOn(ragApi, 'askKitchenGuide').mockRejectedValue(
      new Error('GEMINI_API_KEY puuttuu tai kiintiö (429) ylittyi.'),
    );

    render(<KitchenGuideSection />);

    await user.type(
      screen.getByRole('textbox', { name: /kysymys kotikokkioppaista/i }),
      'Säilyykö pasta jääkaapissa?',
    );
    await user.click(screen.getByRole('button', { name: /kysy oppaista/i }));

    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent(/GEMINI_API_KEY puuttuu/i);
  });
});
