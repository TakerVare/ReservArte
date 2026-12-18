import { describe, expect, it } from 'vitest';
import { createMetaCredentialsSchema } from '../meta-credentials.schema';

const fieldsWithError = (tokenConfigured: boolean, input: object) => {
  const result = createMetaCredentialsSchema(tokenConfigured).safeParse(input);
  return result.success ? [] : result.error.issues.map((issue) => issue.path[0]);
};

describe('createMetaCredentialsSchema', () => {
  it('acepta identificador numérico y token', () => {
    expect(
      fieldsWithError(false, { metaPhoneNumberId: '1234567890', metaAccessToken: 'tok' })
    ).toEqual([]);
  });

  it('rechaza un identificador vacío', () => {
    expect(fieldsWithError(true, { metaPhoneNumberId: '  ', metaAccessToken: '' })).toEqual([
      'metaPhoneNumberId',
    ]);
  });

  it('rechaza un identificador con algo que no sea dígitos', () => {
    for (const id of ['abc-123', '12 34', '12a']) {
      expect(fieldsWithError(true, { metaPhoneNumberId: id, metaAccessToken: '' })).toEqual([
        'metaPhoneNumberId',
      ]);
    }
  });

  it('sin token guardado el token es obligatorio', () => {
    expect(fieldsWithError(false, { metaPhoneNumberId: '123', metaAccessToken: '' })).toEqual([
      'metaAccessToken',
    ]);
  });

  it('con token guardado el token vacío conserva el guardado', () => {
    expect(fieldsWithError(true, { metaPhoneNumberId: '123', metaAccessToken: '' })).toEqual([]);
  });
});
