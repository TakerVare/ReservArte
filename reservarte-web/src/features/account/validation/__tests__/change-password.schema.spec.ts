import { describe, expect, it } from 'vitest';
import { changePasswordSchema } from '../change-password.schema';

const valid = {
  currentPassword: 'Actual123!',
  newPassword: 'Nueva123!',
  confirmPassword: 'Nueva123!',
};

const errors = (values: object) => {
  const result = changePasswordSchema.safeParse({ ...valid, ...values });
  return result.success ? {} : result.error.flatten().fieldErrors;
};

describe('changePasswordSchema', () => {
  it('acepta los datos válidos', () => {
    expect(errors({})).toEqual({});
  });

  it('exige la contraseña actual y la repetición', () => {
    const result = errors({ currentPassword: '', confirmPassword: '' });
    expect(result.currentPassword).toEqual(['La contraseña actual es obligatoria.']);
    expect(result.confirmPassword).toBeDefined();
  });

  it.each([
    ['Ab1!', 'al menos 8'],
    ['nueva123!', 'mayúscula'],
    ['NUEVA123!', 'minúscula'],
    ['NuevaClave!', 'dígito'],
    ['Nueva1234', 'símbolo'],
  ])('rechaza la nueva %s por política (%s)', (newPassword) => {
    expect(errors({ newPassword, confirmPassword: newPassword }).newPassword).toBeDefined();
  });

  it('exige que las dos nuevas sean iguales', () => {
    expect(errors({ confirmPassword: 'Otra123!' }).confirmPassword).toEqual([
      'Las contraseñas no coinciden.',
    ]);
  });
});
