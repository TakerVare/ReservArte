import { describe, expect, it } from 'vitest';
import { profileSchema } from '../profile.schema';

const valid = { firstName: 'Eva', lastName: 'Ruiz', phone: '' };

const errors = (values: object) => {
  const result = profileSchema.safeParse({ ...valid, ...values });
  return result.success ? {} : result.error.flatten().fieldErrors;
};

describe('profileSchema', () => {
  it('acepta nombre y apellidos con el teléfono vacío o ausente', () => {
    expect(errors({})).toEqual({});
    expect(errors({ phone: undefined })).toEqual({});
  });

  it('exige nombre y apellidos', () => {
    const result = errors({ firstName: '  ', lastName: '' });
    expect(result.firstName).toEqual(['El nombre es obligatorio.']);
    expect(result.lastName).toEqual(['Los apellidos son obligatorios.']);
  });

  it('limita nombre y apellidos a 100 caracteres', () => {
    expect(errors({ firstName: 'a'.repeat(100), lastName: 'b'.repeat(100) })).toEqual({});
    const result = errors({ firstName: 'a'.repeat(101), lastName: 'b'.repeat(101) });
    expect(result.firstName).toBeDefined();
    expect(result.lastName).toBeDefined();
  });

  it('acepta un teléfono con prefijo y rechaza letras o más de 20 caracteres', () => {
    expect(errors({ phone: '+34 600 123 456' })).toEqual({});
    expect(errors({ phone: 'abc' }).phone).toBeDefined();
    expect(errors({ phone: '1'.repeat(21) }).phone).toBeDefined();
  });
});
