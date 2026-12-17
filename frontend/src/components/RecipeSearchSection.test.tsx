import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { RecipeSearchSection } from './RecipeSearchSection';
import * as recipesApi from '../api/recipesApi';

describe('RecipeSearchSection', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('AC-3: shows validation prompt on empty input without calling search API', async () => {
    const user = userEvent.setup();
    const searchSpy = vi.spyOn(recipesApi, 'searchRecipes').mockResolvedValue([]);

    render(<RecipeSearchSection onSelectRecipe={vi.fn()} />);

    const input = screen.getByRole('textbox', { name: /raaka-aineet/i });
    await user.clear(input);
    await user.click(screen.getByRole('button', { name: /hae reseptejä/i }));

    expect(await screen.findByText(/lisää vähintään yksi raaka-aine hakua varten/i)).toBeInTheDocument();
    expect(searchSpy).not.toHaveBeenCalled();
  });

  it('AC-2: displays match ratio, missing ingredients, and triggers edit selection', async () => {
    const user = userEvent.setup();
    const onSelect = vi.fn();

    vi.spyOn(recipesApi, 'searchRecipes').mockResolvedValue([
      {
        recipeId: 1,
        title: 'Kermainen kanapasta',
        prepMinutes: 20,
        defaultServings: 4,
        priceTier: 'Edullinen',
        instructions: 'Paista kana ja sekoita pasta ja kerma.',
        matchedCount: 3,
        totalIngredientCount: 4,
        matchedIngredients: ['kanasuikaleet', 'pasta', 'ruokakerma'],
        missingIngredients: ['sipuli'],
      },
    ]);

    render(<RecipeSearchSection onSelectRecipe={onSelect} />);

    await user.type(screen.getByRole('textbox', { name: /raaka-aineet/i }), 'kana, pasta, kerma');
    await user.click(screen.getByRole('button', { name: /hae reseptejä/i }));

    expect(await screen.findByRole('heading', { name: 'Kermainen kanapasta' })).toBeInTheDocument();
    expect(screen.getByText('3/4')).toBeInTheDocument();
    expect(screen.getByText('Puuttuvat:').closest('p')).toHaveTextContent(/puuttuvat:\s*sipuli/i);

    await user.click(screen.getByRole('button', { name: /muokkaa ateriaehdotusta/i }));
    expect(onSelect).toHaveBeenCalledTimes(1);
    expect(onSelect.mock.calls[0][0].recipeId).toBe(1);
  });

  it('AC-3: shows friendly empty state when search returns no matches', async () => {
    const user = userEvent.setup();
    vi.spyOn(recipesApi, 'searchRecipes').mockResolvedValue([]);

    render(<RecipeSearchSection onSelectRecipe={vi.fn()} />);

    await user.type(screen.getByRole('textbox', { name: /raaka-aineet/i }), 'tryffeli');
    await user.click(screen.getByRole('button', { name: /hae reseptejä/i }));

    expect(await screen.findByText(/ei osumia/i)).toBeInTheDocument();
  });

  it('AC-2: shows all-ingredients-found text when missingIngredients is empty', async () => {
    const user = userEvent.setup();
    vi.spyOn(recipesApi, 'searchRecipes').mockResolvedValue([
      {
        recipeId: 3,
        title: 'Tomaattinen linssikeitto',
        prepMinutes: 25,
        defaultServings: 4,
        priceTier: 'Edullinen',
        instructions: 'Kuullota ja keitä.',
        matchedCount: 2,
        totalIngredientCount: 2,
        matchedIngredients: ['punainen linssi', 'tomaattimurska'],
        missingIngredients: [],
      },
    ]);

    render(<RecipeSearchSection onSelectRecipe={vi.fn()} />);

    await user.type(
      screen.getByRole('textbox', { name: /raaka-aineet/i }),
      'punainen linssi, tomaattimurska',
    );
    await user.click(screen.getByRole('button', { name: /hae reseptejä/i }));

    expect(await screen.findByText(/kaikki tarvittavat ainekset löytyvät!/i)).toBeInTheDocument();
    expect(screen.queryByText(/puuttuvat:/i)).not.toBeInTheDocument();
  });
});
