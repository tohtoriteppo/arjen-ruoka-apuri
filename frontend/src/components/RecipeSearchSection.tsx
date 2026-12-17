import { useState, type FormEvent } from 'react';
import {
  parseIngredientsInput,
  searchRecipes,
  type RecipeMatchResult,
} from '../api/recipesApi';

export interface RecipeSearchSectionProps {
  onSelectRecipe: (recipe: RecipeMatchResult) => void;
}

type SearchStatus = 'idle' | 'loading' | 'success' | 'error';

export function RecipeSearchSection({ onSelectRecipe }: RecipeSearchSectionProps) {
  const [rawInput, setRawInput] = useState('');
  const [validationError, setValidationError] = useState<string | null>(null);
  const [status, setStatus] = useState<SearchStatus>('idle');
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [results, setResults] = useState<RecipeMatchResult[]>([]);

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setErrorMessage(null);

    const parsed = parseIngredientsInput(rawInput);
    if (parsed.length === 0) {
      setValidationError('Lisää vähintään yksi raaka-aine hakua varten.');
      return;
    }

    setValidationError(null);
    setStatus('loading');

    try {
      const data = await searchRecipes(parsed);
      setResults(data);
      setStatus('success');
    } catch (error: unknown) {
      setStatus('error');
      setErrorMessage(
        error instanceof Error ? error.message : 'Reseptihaku epäonnistui yllättävästi.',
      );
    }
  }

  return (
    <section className="card" aria-label="Raaka-ainehaku">
      <h2>Hae arkiruokia kaapin aineksilla</h2>
      <p className="hint">
        Syötä kaapistasi löytyvät raaka-aineet pilkulla eroteltuna (esim.{' '}
        <code>kana, pasta, kerma</code>).
      </p>

      <form className="search-form" onSubmit={handleSubmit} noValidate>
        <div className="field-group">
          <label htmlFor="ingredients-input">Raaka-aineet (pilkulla eroteltuna)</label>
          <div className="search-row">
            <input
              id="ingredients-input"
              type="text"
              value={rawInput}
              onChange={(e) => {
                setRawInput(e.target.value);
                if (validationError) {
                  setValidationError(null);
                }
              }}
              placeholder="esim. kana, pasta, kerma"
            />
            <button type="submit" className="btn btn-primary" disabled={status === 'loading'}>
              {status === 'loading' ? 'Haetaan…' : 'Hae reseptejä'}
            </button>
          </div>
        </div>
      </form>

      {validationError && (
        <p className="status-error" role="alert">
          {validationError}
        </p>
      )}

      {status === 'error' && errorMessage && (
        <p className="status-error" role="alert">
          {errorMessage}
        </p>
      )}

      {status === 'success' && results.length === 0 && (
        <div className="empty-state">
          <p>
            <strong>Ei osumia</strong> annetuilla raaka-aineilla. Kokeile muokata tai karsia
            hakusanoja.
          </p>
        </div>
      )}

      {status === 'success' && results.length > 0 && (
        <div className="recipe-grid">
          {results.map((recipe) => (
            <article key={recipe.recipeId} className="recipe-card">
              <div className="recipe-card-header">
                <h3>{recipe.title}</h3>
                <span className="match-badge" aria-label="Osumatarkkuus">
                  {recipe.matchedCount}/{recipe.totalIngredientCount}
                </span>
              </div>

              <p className="meta">
                {recipe.prepMinutes} min · {recipe.priceTier} · {recipe.defaultServings} annosta
              </p>

              {recipe.missingIngredients.length > 0 ? (
                <p className="missing-list">
                  <strong>Puuttuvat:</strong> {recipe.missingIngredients.join(', ')}
                </p>
              ) : (
                <p className="status-ok">Kaikki tarvittavat ainekset löytyvät!</p>
              )}

              <p className="matched-list">
                <strong>Kaapista löytyy:</strong> {recipe.matchedIngredients.join(', ')}
              </p>

              <p className="instructions">{recipe.instructions}</p>

              <div className="card-actions">
                <button
                  type="button"
                  className="btn btn-secondary"
                  onClick={() => onSelectRecipe(recipe)}
                >
                  Muokkaa ateriaehdotusta
                </button>
              </div>
            </article>
          ))}
        </div>
      )}
    </section>
  );
}
