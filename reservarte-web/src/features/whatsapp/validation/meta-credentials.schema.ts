import { z } from 'zod';

/**
 * Credenciales de Meta (espejo de `UpdateWhatsAppSettingsRequestValidator` y
 * `WhatsAppSettingsService`): identificador del número obligatorio y solo dígitos;
 * token obligatorio si no hay uno guardado (vacío = conservar el guardado).
 */
export function metaCredentialsSchema(tokenConfigured: boolean) {
  return z.object({
    metaPhoneNumberId: z
      .string({ required_error: 'Indica el identificador del número.' })
      .trim()
      .min(1, 'Indica el identificador del número.')
      .regex(/^\d*$/, 'El identificador solo lleva dígitos.'),
    metaAccessToken: z
      .string()
      .trim()
      .refine((value) => tokenConfigured || value.length > 0, 'Indica el token de acceso.'),
  });
}

export type MetaCredentialsFormValues = z.infer<ReturnType<typeof metaCredentialsSchema>>;
