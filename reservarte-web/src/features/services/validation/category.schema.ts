import { z } from 'zod';

/**
 * Categoría de servicio (RA-1an3ckthcan). Replica `Create/UpdateServiceCategoryRequestValidator`:
 * si allí cambia una regla, aquí también. El orden llega como texto de un
 * `<input type="number">`; vacío es «falta», no 0.
 */
export const categorySchema = z.object({
  name: z
    .string()
    .trim()
    .min(1, 'El nombre es obligatorio.')
    .max(100, 'El nombre no puede superar los 100 caracteres.'),
  description: z
    .string()
    .max(500, 'La descripción no puede superar los 500 caracteres.')
    .optional()
    .or(z.literal('')),
  color: z
    .string()
    .max(20, 'El color no puede superar los 20 caracteres.')
    .optional()
    .or(z.literal('')),
  displayOrder: z.preprocess(
    (value) => (value === '' || value === null || value === undefined ? undefined : Number(value)),
    z
      .number({
        required_error: 'Indica el orden.',
        invalid_type_error: 'Indica el orden.',
      })
      .int('El orden va en números enteros.')
      .min(0, 'El orden de presentación no puede ser negativo.')
  ),
});

export type CategoryFormValues = z.infer<typeof categorySchema>;
