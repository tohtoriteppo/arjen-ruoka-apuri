import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { MealEditor, type MealDraft } from './MealEditor';

const baseDraft: MealDraft = {
  sourceRecipeId: 1,
  title: 'Kermainen kanapasta',
  ingredients: ['kanasuikaleet', 'pasta', 'ruokakerma'],
  servings: 4,
  notes: 'Paista kana ja keitä pasta.',
};

describe('MealEditor', () => {
  it('AC-4: allows adding and removing ingredients and saves cleaned list', async () => {
    const user = userEvent.setup();
    const onSave = vi.fn().mockResolvedValue(undefined);

    render(
      <MealEditor
        draft={baseDraft}
        isSaving={false}
        serverError={null}
        onSave={onSave}
        onCancel={vi.fn()}
      />,
    );

    const removeButtons = screen.getAllByRole('button', { name: /poista aines/i });
    await user.click(removeButtons[1]); // poista 'pasta' keskeltä

    await user.click(screen.getByRole('button', { name: /lisää aines/i }));
    const inputs = screen.getAllByRole('textbox', { name: /^aines \d+$/i });
    await user.type(inputs[inputs.length - 1], '  valkosipuli  ');

    await user.click(screen.getByRole('button', { name: /tallenna ateria/i }));

    expect(onSave).toHaveBeenCalledTimes(1);
    expect(onSave).toHaveBeenCalledWith(
      {
        sourceRecipeId: 1,
        title: 'Kermainen kanapasta',
        ingredients: ['kanasuikaleet', 'ruokakerma', 'valkosipuli'],
        servings: 4,
        notes: 'Paista kana ja keitä pasta.',
      },
      undefined,
    );
  });

  it('validates empty title, empty ingredients, and servings out of 1-20 range without calling onSave', async () => {
    const user = userEvent.setup();
    const onSave = vi.fn().mockResolvedValue(undefined);

    render(
      <MealEditor
        draft={{ ...baseDraft, ingredients: ['pasta'] }}
        isSaving={false}
        serverError={null}
        onSave={onSave}
        onCancel={vi.fn()}
      />,
    );

    const titleInput = screen.getByLabelText(/aterian nimi/i);
    await user.clear(titleInput);
    await user.click(screen.getByRole('button', { name: /tallenna ateria/i }));
    expect(screen.getByRole('alert')).toHaveTextContent(/aterian nimi on pakollinen/i);
    expect(onSave).not.toHaveBeenCalled();

    await user.type(titleInput, 'Testiateria');
    const ingredientInput = screen.getByRole('textbox', { name: /aines 1/i });
    await user.clear(ingredientInput);
    await user.click(screen.getByRole('button', { name: /tallenna ateria/i }));
    expect(screen.getByRole('alert')).toHaveTextContent(/vähintään yksi raaka-aine/i);
    expect(onSave).not.toHaveBeenCalled();

    await user.type(ingredientInput, 'pasta');
    const servingsInput = screen.getByLabelText(/annosmäärä/i);
    await user.clear(servingsInput);
    await user.type(servingsInput, '21');
    await user.click(screen.getByRole('button', { name: /tallenna ateria/i }));
    expect(screen.getByRole('alert')).toHaveTextContent(/1–20/i);
    expect(onSave).not.toHaveBeenCalled();
  });

  it('resets edits with Palauta and invokes onCancel with Peruuta', async () => {
    const user = userEvent.setup();
    const onCancel = vi.fn();

    render(
      <MealEditor
        draft={baseDraft}
        isSaving={false}
        serverError={null}
        onSave={vi.fn()}
        onCancel={onCancel}
      />,
    );

    const titleInput = screen.getByLabelText(/aterian nimi/i);
    await user.clear(titleInput);
    await user.type(titleInput, 'Muokattu nimi');

    await user.click(screen.getByRole('button', { name: /palauta/i }));
    expect(titleInput).toHaveValue('Kermainen kanapasta');

    await user.click(screen.getByRole('button', { name: /peruuta/i }));
    expect(onCancel).toHaveBeenCalledTimes(1);
  });
});
