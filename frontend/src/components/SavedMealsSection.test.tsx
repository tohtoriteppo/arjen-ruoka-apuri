import { render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { SavedMealsSection } from './SavedMealsSection';

describe('SavedMealsSection', () => {
  it('AC-5: displays saved meal title, servings, ingredients, notes, and updated timestamp', () => {
    render(
      <SavedMealsSection
        meals={[
          {
            id: 1,
            sourceRecipeId: 2,
            title: 'Arkinen kanapasta',
            ingredients: ['kanasuikaleet', 'pasta', 'ruokakerma'],
            servings: 4,
            notes: 'Lisää ripaus mustapippuria.',
            createdAt: '2026-12-17T10:00:00Z',
            updatedAt: '2026-12-17T12:00:00Z',
          },
        ]}
        isLoading={false}
        errorMessage={null}
        deletingId={null}
        onEdit={vi.fn()}
        onDelete={vi.fn()}
      />,
    );

    expect(screen.getByRole('heading', { name: 'Arkinen kanapasta' })).toBeInTheDocument();
    expect(screen.getByText(/4 annosta/i)).toBeInTheDocument();
    expect(screen.getByText(/kanasuikaleet, pasta, ruokakerma/i)).toBeInTheDocument();
    expect(screen.getByText('Lisää ripaus mustapippuria.')).toBeInTheDocument();

    const updatedLabel = screen.getByText(/päivitetty:/i);
    const timeEl = updatedLabel.closest('p')?.querySelector('time');
    expect(timeEl).not.toBeNull();
    expect(timeEl).toHaveAttribute('dateTime', '2026-12-17T12:00:00Z');
  });
});
