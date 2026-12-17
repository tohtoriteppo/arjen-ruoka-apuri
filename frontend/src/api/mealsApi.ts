export interface SavedMeal {
  id: number;
  sourceRecipeId: number | null;
  title: string;
  ingredients: string[];
  servings: number;
  notes: string;
  createdAt: string;
  updatedAt: string;
}

export interface SaveMealInput {
  sourceRecipeId: number | null;
  title: string;
  ingredients: string[];
  servings: number;
  notes: string;
}

async function readApiError(response: Response, fallback: string): Promise<string> {
  try {
    const payload = (await response.json()) as { error?: string };
    if (payload.error) {
      return payload.error;
    }
  } catch {
    // Ei JSON-virherunkoa
  }
  return fallback;
}

export async function fetchSavedMeals(): Promise<SavedMeal[]> {
  const response = await fetch('/api/meals');
  if (!response.ok) {
    throw new Error(
      await readApiError(response, `Tallennettujen aterioiden haku epäonnistui (${response.status}).`),
    );
  }
  return (await response.json()) as SavedMeal[];
}

export async function createSavedMeal(input: SaveMealInput): Promise<SavedMeal> {
  const response = await fetch('/api/meals', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(input),
  });
  if (!response.ok) {
    throw new Error(
      await readApiError(response, `Aterian tallennus epäonnistui (${response.status}).`),
    );
  }
  return (await response.json()) as SavedMeal;
}

export async function updateSavedMeal(id: number, input: SaveMealInput): Promise<SavedMeal> {
  const response = await fetch(`/api/meals/${id}`, {
    method: 'PUT',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(input),
  });
  if (!response.ok) {
    throw new Error(
      await readApiError(response, `Aterian päivitys epäonnistui (${response.status}).`),
    );
  }
  return (await response.json()) as SavedMeal;
}

export async function deleteSavedMeal(id: number): Promise<void> {
  const response = await fetch(`/api/meals/${id}`, {
    method: 'DELETE',
  });
  if (!response.ok) {
    throw new Error(
      await readApiError(response, `Aterian poisto epäonnistui (${response.status}).`),
    );
  }
}
