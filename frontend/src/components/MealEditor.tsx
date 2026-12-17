import { useEffect, useState, type FormEvent } from 'react';
import type { SaveMealInput } from '../api/mealsApi';

export interface MealDraft {
  id?: number;
  sourceRecipeId: number | null;
  title: string;
  ingredients: string[];
  servings: number;
  notes: string;
}

export interface MealEditorProps {
  draft: MealDraft;
  isSaving: boolean;
  serverError: string | null;
  onSave: (input: SaveMealInput, existingId?: number) => Promise<void>;
  onCancel: () => void;
}

export function MealEditor({
  draft,
  isSaving,
  serverError,
  onSave,
  onCancel,
}: MealEditorProps) {
  const [title, setTitle] = useState(draft.title);
  const [servings, setServings] = useState(String(draft.servings));
  const [ingredients, setIngredients] = useState<string[]>(
    draft.ingredients.length > 0 ? draft.ingredients : [''],
  );
  const [notes, setNotes] = useState(draft.notes);
  const [validationError, setValidationError] = useState<string | null>(null);

  useEffect(() => {
    setTitle(draft.title);
    setServings(String(draft.servings));
    setIngredients(draft.ingredients.length > 0 ? draft.ingredients : ['']);
    setNotes(draft.notes);
    setValidationError(null);
  }, [draft]);

  function handleIngredientChange(index: number, value: string) {
    setIngredients((prev) => prev.map((item, i) => (i === index ? value : item)));
  }

  function handleAddIngredient() {
    setIngredients((prev) => [...prev, '']);
  }

  function handleRemoveIngredient(index: number) {
    setIngredients((prev) => prev.filter((_, i) => i !== index));
  }

  function handleResetToOriginal() {
    setTitle(draft.title);
    setServings(String(draft.servings));
    setIngredients(draft.ingredients.length > 0 ? draft.ingredients : ['']);
    setNotes(draft.notes);
    setValidationError(null);
  }

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();

    const trimmedTitle = title.trim();
    if (!trimmedTitle) {
      setValidationError('Aterian nimi on pakollinen.');
      return;
    }

    const cleanedIngredients = ingredients.map((item) => item.trim()).filter(Boolean);
    if (cleanedIngredients.length === 0) {
      setValidationError('Lisää vähintään yksi raaka-aine.');
      return;
    }

    const parsedServings = Number(servings);
    if (!Number.isInteger(parsedServings) || parsedServings < 1 || parsedServings > 20) {
      setValidationError('Annosmäärän tulee olla kokonaisluku väliltä 1–20.');
      return;
    }

    setValidationError(null);
    await onSave(
      {
        sourceRecipeId: draft.sourceRecipeId,
        title: trimmedTitle,
        ingredients: cleanedIngredients,
        servings: parsedServings,
        notes: notes.trim(),
      },
      draft.id,
    );
  }

  const isEditingExisting = draft.id !== undefined;

  return (
    <section className="card editor-card" aria-label="Aterian muokkaus">
      <h2>{isEditingExisting ? 'Muokkaa tallennettua ateriaa' : 'Muokkaa ateriaehdotusta'}</h2>

      <form onSubmit={handleSubmit} noValidate>
        <div className="field-group">
          <label htmlFor="meal-title">Aterian nimi</label>
          <input
            id="meal-title"
            type="text"
            value={title}
            onChange={(e) => setTitle(e.target.value)}
          />
        </div>

        <div className="field-group">
          <label htmlFor="meal-servings">Annosmäärä</label>
          <input
            id="meal-servings"
            type="number"
            min={1}
            max={20}
            value={servings}
            onChange={(e) => setServings(e.target.value)}
          />
        </div>

        <div className="field-group">
          <span className="field-label">Ainekset</span>
          <div className="ingredient-rows">
            {ingredients.map((item, index) => (
              <div key={index} className="ingredient-row">
                <input
                  type="text"
                  aria-label={`Aines ${index + 1}`}
                  value={item}
                  onChange={(e) => handleIngredientChange(index, e.target.value)}
                  placeholder="esim. kanasuikaleet"
                />
                <button
                  type="button"
                  className="btn btn-ghost"
                  onClick={() => handleRemoveIngredient(index)}
                  disabled={ingredients.length <= 1}
                >
                  Poista aines
                </button>
              </div>
            ))}
          </div>
          <div>
            <button type="button" className="btn btn-secondary" onClick={handleAddIngredient}>
              Lisää aines
            </button>
          </div>
        </div>

        <div className="field-group">
          <label htmlFor="meal-notes">Muistiinpano / valmistusohje</label>
          <textarea
            id="meal-notes"
            rows={3}
            value={notes}
            onChange={(e) => setNotes(e.target.value)}
          />
        </div>

        {validationError && (
          <p className="status-error" role="alert">
            {validationError}
          </p>
        )}

        {serverError && (
          <p className="status-error" role="alert">
            {serverError}
          </p>
        )}

        <div className="card-actions">
          <button type="submit" className="btn btn-primary" disabled={isSaving}>
            {isSaving
              ? 'Tallennetaan…'
              : isEditingExisting
                ? 'Tallenna muutokset'
                : 'Tallenna ateria'}
          </button>
          <button type="button" className="btn btn-secondary" onClick={handleResetToOriginal}>
            Palauta
          </button>
          <button type="button" className="btn btn-ghost" onClick={onCancel}>
            Peruuta
          </button>
        </div>
      </form>
    </section>
  );
}
