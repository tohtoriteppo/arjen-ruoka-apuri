import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { App } from './App';
import type { SavedMeal } from './api/mealsApi';

function mockAppFetch(initialMeals: SavedMeal[] = []) {
  let meals = [...initialMeals];
  let nextId = 10;

  return vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
    const url = typeof input === 'string' ? input : input instanceof Request ? input.url : String(input);
    const method = (init?.method ?? 'GET').toUpperCase();

    if (url.endsWith('/api/health')) {
      return new Response(
        JSON.stringify({ status: 'ok', databaseConnected: true, stage: 'v1' }),
        { status: 200, headers: { 'Content-Type': 'application/json' } },
      );
    }

    if (url.endsWith('/api/recipes/search') && method === 'POST') {
      return new Response(
        JSON.stringify({
          results: [
            {
              recipeId: 1,
              title: 'Kermainen kanapasta',
              prepMinutes: 20,
              defaultServings: 4,
              priceTier: 'Edullinen',
              instructions: 'Paista kana ja keitä pasta.',
              matchedCount: 3,
              totalIngredientCount: 4,
              matchedIngredients: ['kanasuikaleet', 'pasta', 'ruokakerma'],
              missingIngredients: ['sipuli'],
            },
          ],
        }),
        { status: 200, headers: { 'Content-Type': 'application/json' } },
      );
    }

    if (url.endsWith('/api/meals') && method === 'GET') {
      return new Response(JSON.stringify(meals), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    }

    if (url.endsWith('/api/meals') && method === 'POST') {
      const body = JSON.parse(String(init?.body ?? '{}'));
      const created: SavedMeal = {
        id: nextId++,
        sourceRecipeId: body.sourceRecipeId ?? null,
        title: body.title,
        ingredients: body.ingredients,
        servings: body.servings,
        notes: body.notes ?? '',
        createdAt: '2026-12-17T12:00:00Z',
        updatedAt: '2026-12-17T12:00:00Z',
      };
      meals = [created, ...meals];
      return new Response(JSON.stringify(created), {
        status: 201,
        headers: { 'Content-Type': 'application/json' },
      });
    }

    if (url.match(/\/api\/meals\/\d+$/) && method === 'PUT') {
      const id = Number(url.split('/').pop());
      const body = JSON.parse(String(init?.body ?? '{}'));
      const existing = meals.find((m) => m.id === id);
      if (!existing) {
        return new Response(null, { status: 404 });
      }
      const updated: SavedMeal = {
        ...existing,
        title: body.title,
        ingredients: body.ingredients,
        servings: body.servings,
        notes: body.notes ?? '',
        updatedAt: '2026-12-17T12:05:00Z',
      };
      meals = meals.map((m) => (m.id === id ? updated : m));
      return new Response(JSON.stringify(updated), {
        status: 200,
        headers: { 'Content-Type': 'application/json' },
      });
    }

    if (url.match(/\/api\/meals\/\d+$/) && method === 'DELETE') {
      const id = Number(url.split('/').pop());
      meals = meals.filter((m) => m.id !== id);
      return new Response(null, { status: 204 });
    }

    return new Response(null, { status: 404 });
  });
}

describe('App', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('renders application title and backend health status without prohibited claims', async () => {
    mockAppFetch();

    render(<App />);

    expect(screen.getByRole('heading', { name: 'Arjen ruoka-apuri' })).toBeInTheDocument();
    expect(await screen.findByText(/yhdistetty/i)).toBeInTheDocument();

    const bodyText = document.body.textContent ?? '';
    expect(bodyText).not.toMatch(/kalori|makro|allergiaturvall/i);
  });

  it('AC-4 & AC-5: lets user search, customize a meal, and save it to the saved meals list', async () => {
    const user = userEvent.setup();
    mockAppFetch();

    render(<App />);

    await user.type(screen.getByRole('textbox', { name: /raaka-aineet/i }), 'kana, pasta, kerma');
    await user.click(screen.getByRole('button', { name: /hae reseptejä/i }));

    await screen.findByRole('heading', { name: 'Kermainen kanapasta' });
    await user.click(screen.getByRole('button', { name: /muokkaa ateriaehdotusta/i }));

    const titleInput = screen.getByLabelText(/aterian nimi/i);
    await user.clear(titleInput);
    await user.type(titleInput, 'Oma arkikanapasta');

    const servingsInput = screen.getByLabelText(/annosmäärä/i);
    await user.clear(servingsInput);
    await user.type(servingsInput, '2');

    const notesInput = screen.getByLabelText(/muistiinpano/i);
    await user.clear(notesInput);
    await user.type(notesInput, 'Lisää ripaus sitruunaa.');

    await user.click(screen.getByRole('button', { name: /tallenna ateria/i }));

    const savedSection = screen.getByRole('region', { name: /tallennetut ateriat/i });
    expect(await within(savedSection).findByText('Oma arkikanapasta')).toBeInTheDocument();
    expect(within(savedSection).getByText(/2 annosta/i)).toBeInTheDocument();
  });

  it('AC-6: lets user edit and delete an existing saved meal', async () => {
    const user = userEvent.setup();
    mockAppFetch([
      {
        id: 5,
        sourceRecipeId: 1,
        title: 'Vanha pasta',
        ingredients: ['pasta', 'tomaatti'],
        servings: 3,
        notes: 'Vanha ohje',
        createdAt: '2026-12-17T10:00:00Z',
        updatedAt: '2026-12-17T10:00:00Z',
      },
    ]);

    render(<App />);

    const savedSection = screen.getByRole('region', { name: /tallennetut ateriat/i });
    expect(await within(savedSection).findByText('Vanha pasta')).toBeInTheDocument();

    await user.click(within(savedSection).getByRole('button', { name: /muokkaa/i }));

    const titleInput = screen.getByLabelText(/aterian nimi/i);
    await user.clear(titleInput);
    await user.type(titleInput, 'Päivitetty pasta');
    await user.click(screen.getByRole('button', { name: /tallenna muutokset/i }));

    expect(await within(savedSection).findByText('Päivitetty pasta')).toBeInTheDocument();

    await user.click(within(savedSection).getByRole('button', { name: /poista/i }));
    expect(within(savedSection).queryByText('Päivitetty pasta')).not.toBeInTheDocument();
    expect(await within(savedSection).findByText(/et ole vielä tallentanut omia aterioita/i)).toBeInTheDocument();
  });
});
