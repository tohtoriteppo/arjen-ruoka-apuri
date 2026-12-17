import { describe, expect, it } from 'vitest';
import { parseIngredientsInput } from './recipesApi';

describe('parseIngredientsInput', () => {
  it('splits comma-separated ingredients, trims, drops empty items and duplicates, and preserves multi-word ingredients', () => {
    expect(parseIngredientsInput(' kana , pasta, KANA ,  , punainen linssi , tomaattimurska ')).toEqual([
      'kana',
      'pasta',
      'punainen linssi',
      'tomaattimurska',
    ]);
  });

  it('returns an empty array for empty or whitespace-only input', () => {
    expect(parseIngredientsInput('   , ,  ')).toEqual([]);
    expect(parseIngredientsInput('')).toEqual([]);
  });
});
