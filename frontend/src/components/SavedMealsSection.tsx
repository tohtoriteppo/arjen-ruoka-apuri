import type { SavedMeal } from '../api/mealsApi';

export interface SavedMealsSectionProps {
  meals: SavedMeal[];
  isLoading: boolean;
  errorMessage: string | null;
  deletingId: number | null;
  onEdit: (meal: SavedMeal) => void;
  onDelete: (id: number) => void;
}

const savedAtFormatter = new Intl.DateTimeFormat('fi-FI', {
  dateStyle: 'short',
  timeStyle: 'short',
});

function formatSavedAt(isoDate: string): string {
  const parsed = new Date(isoDate);
  if (Number.isNaN(parsed.getTime())) {
    return isoDate;
  }
  return savedAtFormatter.format(parsed);
}

export function SavedMealsSection({
  meals,
  isLoading,
  errorMessage,
  deletingId,
  onEdit,
  onDelete,
}: SavedMealsSectionProps) {
  return (
    <section className="card" aria-label="Tallennetut ateriat">
      <h2>Omat tallennetut ateriat</h2>

      {isLoading && <p>Ladataan tallennettuja aterioita…</p>}

      {errorMessage && (
        <p className="status-error" role="alert">
          {errorMessage}
        </p>
      )}

      {!isLoading && !errorMessage && meals.length === 0 && (
        <p className="empty-state">Et ole vielä tallentanut omia aterioita.</p>
      )}

      {!isLoading && meals.length > 0 && (
        <div className="saved-list">
          {meals.map((meal) => (
            <article key={meal.id} className="saved-card">
              <div className="recipe-card-header">
                <h3>{meal.title}</h3>
                <span className="meta">{meal.servings} annosta</span>
              </div>

              <p className="meta">
                Päivitetty: <time dateTime={meal.updatedAt}>{formatSavedAt(meal.updatedAt)}</time>
              </p>

              <p className="matched-list">
                <strong>Ainekset:</strong> {meal.ingredients.join(', ')}
              </p>

              {meal.notes && <p className="instructions">{meal.notes}</p>}

              <div className="card-actions">
                <button
                  type="button"
                  className="btn btn-secondary"
                  onClick={() => onEdit(meal)}
                >
                  Muokkaa
                </button>
                <button
                  type="button"
                  className="btn btn-danger"
                  disabled={deletingId === meal.id}
                  onClick={() => onDelete(meal.id)}
                >
                  {deletingId === meal.id ? 'Poistetaan…' : 'Poista'}
                </button>
              </div>
            </article>
          ))}
        </div>
      )}
    </section>
  );
}
