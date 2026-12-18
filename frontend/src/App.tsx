import { useEffect, useState } from 'react';
import { fetchHealth, type HealthStatus } from './api/healthApi';
import {
  createSavedMeal,
  deleteSavedMeal,
  fetchSavedMeals,
  updateSavedMeal,
  type SavedMeal,
  type SaveMealInput,
} from './api/mealsApi';
import type { RecipeMatchResult } from './api/recipesApi';
import { KitchenGuideSection } from './components/KitchenGuideSection';
import { MealEditor, type MealDraft } from './components/MealEditor';
import { RecipeSearchSection } from './components/RecipeSearchSection';
import { SavedMealsSection } from './components/SavedMealsSection';

type HealthState =
  | { kind: 'loading' }
  | { kind: 'ready'; data: HealthStatus }
  | { kind: 'error'; message: string };

export function App() {
  const [health, setHealth] = useState<HealthState>({ kind: 'loading' });
  const [savedMeals, setSavedMeals] = useState<SavedMeal[]>([]);
  const [mealsLoading, setMealsLoading] = useState(true);
  const [mealsError, setMealsError] = useState<string | null>(null);
  const [activeDraft, setActiveDraft] = useState<MealDraft | null>(null);
  const [isSavingMeal, setIsSavingMeal] = useState(false);
  const [saveError, setSaveError] = useState<string | null>(null);
  const [saveNotice, setSaveNotice] = useState<string | null>(null);
  const [deletingId, setDeletingId] = useState<number | null>(null);

  useEffect(() => {
    let active = true;

    fetchHealth()
      .then((data) => {
        if (active) {
          setHealth({ kind: 'ready', data });
        }
      })
      .catch((error: unknown) => {
        if (active) {
          const message =
            error instanceof Error ? error.message : 'Yhteyttä taustapalveluun ei saatu.';
          setHealth({ kind: 'error', message });
        }
      });

    fetchSavedMeals()
      .then((meals) => {
        if (active) {
          setSavedMeals(meals);
          setMealsLoading(false);
        }
      })
      .catch((error: unknown) => {
        if (active) {
          setMealsError(
            error instanceof Error
              ? error.message
              : 'Tallennettujen aterioiden lataus epäonnistui.',
          );
          setMealsLoading(false);
        }
      });

    return () => {
      active = false;
    };
  }, []);

  function handleSelectRecipe(recipe: RecipeMatchResult) {
    setSaveError(null);
    setSaveNotice(null);
    const combinedIngredients = [
      ...recipe.matchedIngredients,
      ...recipe.missingIngredients,
    ];
    setActiveDraft({
      sourceRecipeId: recipe.recipeId,
      title: recipe.title,
      ingredients: combinedIngredients,
      servings: recipe.defaultServings,
      notes: recipe.instructions,
    });
  }

  function handleEditSavedMeal(meal: SavedMeal) {
    setSaveError(null);
    setSaveNotice(null);
    setActiveDraft({
      id: meal.id,
      sourceRecipeId: meal.sourceRecipeId,
      title: meal.title,
      ingredients: meal.ingredients,
      servings: meal.servings,
      notes: meal.notes,
    });
  }

  async function handleSaveMeal(input: SaveMealInput, existingId?: number) {
    setIsSavingMeal(true);
    setSaveError(null);

    try {
      if (existingId !== undefined) {
        const updated = await updateSavedMeal(existingId, input);
        setSavedMeals((prev) => [updated, ...prev.filter((m) => m.id !== existingId)]);
        setSaveNotice(`Päivitettiin ateria "${updated.title}".`);
      } else {
        const created = await createSavedMeal(input);
        setSavedMeals((prev) => [created, ...prev]);
        setSaveNotice(`Tallennettiin ateria "${created.title}".`);
      }
      setActiveDraft(null);
    } catch (error: unknown) {
      setSaveError(
        error instanceof Error ? error.message : 'Aterian tallennus epäonnistui.',
      );
    } finally {
      setIsSavingMeal(false);
    }
  }

  async function handleDeleteMeal(id: number) {
    setDeletingId(id);
    setMealsError(null);
    setSaveNotice(null);

    try {
      await deleteSavedMeal(id);
      setSavedMeals((prev) => prev.filter((m) => m.id !== id));
      if (activeDraft?.id === id) {
        setActiveDraft(null);
      }
    } catch (error: unknown) {
      setMealsError(
        error instanceof Error ? error.message : 'Aterian poisto epäonnistui.',
      );
    } finally {
      setDeletingId(null);
    }
  }

  return (
    <main className="page">
      <header className="hero">
        <div className="hero-top">
          <div>
            <p className="eyebrow">Arkiruoka-avustin (v1)</p>
            <h1>Arjen ruoka-apuri</h1>
            <p className="subtitle">
              Etsi edullisia arkiruokia kaapista löytyvillä aineksilla, muokkaa ehdotusta ja
              tallenna omat ateriasi.
            </p>
          </div>
          <div className="health-pill" aria-labelledby="health-heading">
            <span id="health-heading" className="sr-only">
              Taustapalvelun ja tietokannan tila
            </span>
            {health.kind === 'loading' && <span>Tarkistetaan palvelua…</span>}
            {health.kind === 'ready' && (
              <span className="status-ok">
                Tila: <strong>{health.data.status}</strong> — SQLite:{' '}
                <strong>{health.data.databaseConnected ? 'yhdistetty' : 'ei yhteyttä'}</strong>
              </span>
            )}
            {health.kind === 'error' && (
              <span className="status-error">Taustapalvelu ei vastaa ({health.message})</span>
            )}
          </div>
        </div>
      </header>

      <RecipeSearchSection onSelectRecipe={handleSelectRecipe} />

      {saveNotice && (
        <p className="notice-ok" role="status">
          {saveNotice}
        </p>
      )}

      {activeDraft && (
        <MealEditor
          draft={activeDraft}
          isSaving={isSavingMeal}
          serverError={saveError}
          onSave={handleSaveMeal}
          onCancel={() => {
            setActiveDraft(null);
            setSaveError(null);
          }}
        />
      )}

      <SavedMealsSection
        meals={savedMeals}
        isLoading={mealsLoading}
        errorMessage={mealsError}
        deletingId={deletingId}
        onEdit={handleEditSavedMeal}
        onDelete={handleDeleteMeal}
      />

      <KitchenGuideSection />
    </main>
  );
}

export default App;
