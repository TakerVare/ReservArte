using AwesomeAssertions;
using ReservArte.Application.DTOs.Organizations;
using ReservArte.Application.Validators.Organizations;
using ReservArte.Domain.Entities;
using Xunit;

namespace ReservArte.UnitTests;

/// <summary>
/// Validación de la configuración de WhatsApp del centro (H-51). Desde `1an3ckth3vv` (A2) la
/// petición no lleva sesión de WAHA. Tests de aceptación escritos por Claude (H-69): no se modifican.
/// </summary>
public class WhatsAppSettingsValidatorTests
{
    private static readonly UpdateWhatsAppSettingsRequestValidator Validator = new();

    [Fact]
    public void Un_proveedor_fuera_del_catalogo_se_rechaza()
    {
        var request = new UpdateWhatsAppSettingsRequest(
            Provider: "twilio",
            MetaPhoneNumberId: null,
            MetaAccessToken: null,
            AcceptWahaRisk: false);

        Validator.Validate(request).Errors.Should().ContainSingle()
            .Which.PropertyName.Should().Be(nameof(UpdateWhatsAppSettingsRequest.Provider));
    }

    [Fact]
    public void Con_WAHA_y_el_riesgo_aceptado_no_se_exige_sesion()
    {
        // `1an3ckth3vv` (A2): la sesión es siempre `default` y no forma parte de la petición.
        var request = new UpdateWhatsAppSettingsRequest(
            Provider: WhatsAppProviders.Waha,
            MetaPhoneNumberId: null,
            MetaAccessToken: null,
            AcceptWahaRisk: true);

        Validator.Validate(request).IsValid.Should().BeTrue();
        typeof(UpdateWhatsAppSettingsRequest).GetProperty("WahaSession").Should().BeNull();
    }

    [Fact]
    public void Con_WAHA_hay_que_aceptar_el_riesgo()
    {
        var request = new UpdateWhatsAppSettingsRequest(
            Provider: WhatsAppProviders.Waha,
            MetaPhoneNumberId: null,
            MetaAccessToken: null,
            AcceptWahaRisk: false);

        Validator.Validate(request).Errors.Should().ContainSingle()
            .Which.PropertyName.Should().Be(nameof(UpdateWhatsAppSettingsRequest.AcceptWahaRisk));
    }

    [Fact]
    public void Con_Meta_el_numero_es_obligatorio_y_solo_digitos()
    {
        var request = new UpdateWhatsAppSettingsRequest(
            Provider: WhatsAppProviders.Meta,
            MetaPhoneNumberId: "abc-123",
            MetaAccessToken: "token-x",
            AcceptWahaRisk: false);

        Validator.Validate(request).Errors.Should().ContainSingle()
            .Which.PropertyName.Should().Be(nameof(UpdateWhatsAppSettingsRequest.MetaPhoneNumberId));
    }

    [Fact]
    public void Sin_proveedor_no_se_exige_nada_mas()
    {
        var request = new UpdateWhatsAppSettingsRequest(
            Provider: WhatsAppProviders.None,
            MetaPhoneNumberId: null,
            MetaAccessToken: null,
            AcceptWahaRisk: false);

        Validator.Validate(request).IsValid.Should().BeTrue();
    }
}
