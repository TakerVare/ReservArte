import { z } from 'zod';

/**
 * Credenciales de Meta: el identificador del número es obligatorio; el token puede
 * ir vacío (con uno ya guardado, conserva el guardado).
 */
export const metaCredentialsSchema = z.object({
  metaPhoneNumberId: z.string().trim().min(1, 'Indica el identificador del número.'),
  metaAccessToken: z.string().trim().optional().default(''),
});

export type MetaCredentialsFormValues = z.infer<typeof metaCredentialsSchema>;
