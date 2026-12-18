import { describe, expect, it } from 'vitest';
import { categorySchema } from '../category.schema';

const valid = { name: 'Cejas', description: '', color: '', displayOrder: '0' };

const errors = (values: object) => {
  const result = categorySchema.safeParse({ ...valid, ...values });
  return result.success ? {} : result.error.flatten().fieldErrors;
};

describe('categorySchema', () => {
  it('acepta una categoría mínima y convierte el orden a número', () => {
    const result = categorySchema.safeParse(valid);
    expect(result.success && result.data.displayOrder).toBe(0);
  });

  it('el nombre es obligatorio y no pasa de 100 caracteres', () => {
    expect(errors({ name: '   ' }).name).toEqual(['El nombre es obligatorio.']);
    expect(errors({ name: 'a'.repeat(101) }).name).toEqual([
      'El nombre no puede superar los 100 caracteres.',
    ]);
    expect(errors({ name: 'a'.repeat(100) })).toEqual({});
  });

  it('la descripción no pasa de 500 caracteres', () => {
    expect(errors({ description: 'a'.repeat(500) })).toEqual({});
    expect(errors({ description: 'a'.repeat(501) }).description).toEqual([
      'La descripción no puede superar los 500 caracteres.',
    ]);
  });

  it('el color es opcional y no pasa de 20 caracteres', () => {
    expect(errors({ color: '#ff00aa' })).toEqual({});
    expect(errors({ color: 'a'.repeat(21) }).color).toBeDefined();
  });

  it('el orden es un entero no negativo y vacío falta', () => {
    expect(errors({ displayOrder: '' }).displayOrder).toEqual(['Indica el orden.']);
    expect(errors({ displayOrder: '-1' }).displayOrder).toEqual([
      'El orden de presentación no puede ser negativo.',
    ]);
    expect(errors({ displayOrder: '1.5' }).displayOrder).toEqual([
      'El orden va en números enteros.',
    ]);
    expect(errors({ displayOrder: '3' })).toEqual({});
  });
});
