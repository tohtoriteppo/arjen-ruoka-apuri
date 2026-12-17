export interface RecipeMatchResult {
  recipeId: number;
  title: string;
  prepMinutes: number;
  defaultServings: number;
  priceTier: string;
  instructions: string;
  matchedCount: number;
  totalIngredientCount: number;
  matchedIngredients: string[];
  missingIngredients: string[];
}

export function parseIngredientsInput(rawInput: string): string[] {
  const seen = new Set<string>();
  const result: string[] = [];

  for (const part of rawInput.split(',')) {
    const trimmed = part.trim();
    if (!trimmed) {
      continue;
    }

    const key = trimmed.toLocaleLowerCase('fi-FI');
    if (seen.has(key)) {
      continue;
    }

    seen.add(key);
    result.push(trimmed);
  }

  return result;
}

export async function searchRecipes(ingredients: string[]): Promise<RecipeMatchResult[]> {
  const response = await fetch('/api/recipes/search', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ ingredients }),
  });

  if (!response.ok) {
    let message = `Reseptihaku epäonnistui (tilakoodi ${response.status}).`;
    try {
      const payload = (await response.json()) as { error?: string };
      if (payload.error) {
        message = payload.error;
      }
    } catch {
      // Käytetään oletusvirheviestiä, jos runko ei ole JSONia
    }
    throw new Error(message);
  }

  const data = (await response.json()) as { results: RecipeMatchResult[] };
  return data.results;
}
