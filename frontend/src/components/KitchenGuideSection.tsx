import { useState, type FormEvent } from 'react';
import { askKitchenGuide, type RagAnswerResponse } from '../api/ragApi';

type AskStatus = 'idle' | 'loading' | 'success' | 'error';

const EXAMPLE_QUESTIONS = [
  'Kuinka kauan kypsennetty pasta säilyy jääkaapissa?',
  'Millä voin korvata 2 dl ruokakermaa?',
  'Miten 4 annoksen resepti kannattaa jakaa kahdelle?',
];

export function KitchenGuideSection() {
  const [question, setQuestion] = useState('');
  const [validationError, setValidationError] = useState<string | null>(null);
  const [status, setStatus] = useState<AskStatus>('idle');
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [result, setResult] = useState<RagAnswerResponse | null>(null);

  async function submitQuestion(rawQuestion: string) {
    const trimmed = rawQuestion.trim();
    setErrorMessage(null);

    if (!trimmed) {
      setValidationError('Kirjoita kysymys ennen hakua.');
      return;
    }

    setValidationError(null);
    setStatus('loading');

    try {
      const response = await askKitchenGuide(trimmed);
      setResult(response);
      setStatus('success');
    } catch (error: unknown) {
      setStatus('error');
      setErrorMessage(
        error instanceof Error
          ? error.message
          : 'Kysely kotikokkioppaista epäonnistui yllättävästi.',
      );
    }
  }

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    await submitQuestion(question);
  }

  async function handleExampleClick(example: string) {
    setQuestion(example);
    await submitQuestion(example);
  }

  return (
    <section className="card" aria-labelledby="kitchen-guide-heading">
      <h2 id="kitchen-guide-heading">Kysy kotikokkioppaista</h2>
      <p className="hint">
        Kysy säilyvyydestä, pakastamisesta, hävikin vähentämisestä, ainesten korvaamisesta tai
        arkiruoan suunnittelusta paikallisten harjoitusoppaiden perusteella.
      </p>

      <div className="example-chips" aria-label="Esimerkkikysymykset">
        {EXAMPLE_QUESTIONS.map((example) => (
          <button
            key={example}
            type="button"
            className="btn btn-secondary btn-chip"
            disabled={status === 'loading'}
            onClick={() => handleExampleClick(example)}
          >
            {example}
          </button>
        ))}
      </div>

      <form className="search-form" onSubmit={handleSubmit} noValidate>
        <div className="field-group">
          <label htmlFor="kitchen-guide-input">Kysymys kotikokkioppaista</label>
          <div className="search-row">
            <input
              id="kitchen-guide-input"
              type="text"
              value={question}
              onChange={(e) => {
                setQuestion(e.target.value);
                if (validationError) {
                  setValidationError(null);
                }
              }}
              placeholder="Kysy säilyvyydestä, pakastamisesta tai ainesten korvaamisesta…"
            />
            <button type="submit" className="btn btn-primary" disabled={status === 'loading'}>
              {status === 'loading' ? 'Haetaan vastausta…' : 'Kysy oppaista'}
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

      {status === 'success' && result && (
        <div className="guide-result">
          {result.grounded ? (
            <div className="guide-answer-card">
              <div className="guide-answer-header">
                <span className="match-badge">Lähdeperusteinen vastaus</span>
                <span className="meta">Malli: {result.model}</span>
              </div>
              <p className="guide-answer-text">{result.answer}</p>
            </div>
          ) : (
            <div className="empty-state">
              <p className="guide-not-found-title">
                <strong>Ei vastausta lähdeoppaista</strong>
              </p>
              <p className="guide-answer-text">{result.answer}</p>
              {result.sources.length > 0 && (
                <p className="meta">Tarkistetut katkelmat eivät sisältäneet kysyttyä tietoa.</p>
              )}
            </div>
          )}

          {result.sources.length > 0 && (
            <details className="guide-sources" open={result.grounded}>
              <summary>Lähteet ({result.sources.length})</summary>
              <ul className="guide-source-list">
                {result.sources.map((source) => (
                  <li
                    key={source.chunkId}
                    className={`guide-source-item ${source.cited ? 'guide-source-cited' : ''}`}
                  >
                    <div className="guide-source-meta">
                      <strong>[{source.number}]</strong>{' '}
                      {source.cited && <span className="cited-badge">Viitattu</span>}{' '}
                      <span className="guide-source-doc">{source.document}</span> —{' '}
                      <span>{source.title}</span>{' '}
                      <span className="meta">(piste {source.score.toFixed(2)})</span>
                    </div>
                    <p className="guide-source-text">{source.text}</p>
                  </li>
                ))}
              </ul>
            </details>
          )}
        </div>
      )}
    </section>
  );
}
