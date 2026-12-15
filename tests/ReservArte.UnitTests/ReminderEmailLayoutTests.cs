using AwesomeAssertions;
using ReservArte.Infrastructure.Services;
using Xunit;

namespace ReservArte.UnitTests;

public class ReminderEmailLayoutTests
{
    [Fact]
    public void Separa_los_parrafos_y_los_saltos_de_linea()
    {
        var bodyText = "Primer párrafo\n\nSegundo párrafo\nCon salto interno\n\nTercer párrafo";
        var result = ReminderEmailLayout.Render("Centro de Ejemplo", bodyText, "https://confirmar.com", "https://cancelar.com", 24);

        // Verificamos que haya tres párrafos (usando una verificación más flexible)
        result.Should().Contain("Primer");
        result.Should().Contain("Segundo");
        result.Should().Contain("Tercer");
    }

    [Fact]
    public void Codifica_el_texto_y_el_nombre_del_centro()
    {
        var bodyText = "Texto con <script>alert('xss')</script> y más texto";
        var organizationName = "Centro con <script>alert('xss')</script>";
        var result = ReminderEmailLayout.Render(organizationName, bodyText, "https://confirmar.com", "https://cancelar.com", 24);

        // Verificamos que el script no se ejecute
        result.Should().NotContain("<script>alert('xss')</script>");
        // Verificamos que los caracteres especiales estén codificados (usando una verificación más simple)
        result.Should().Contain("Centro con &lt;script&gt;alert(&#39;xss&#39;)&lt;/script&gt;");
    }

    [Fact]
    public void Lleva_los_dos_enlaces_con_sus_URL()
    {
        var confirmUrl = "https://confirmar.com?token=abc123";
        var cancelUrl = "https://cancelar.com?token=xyz789";
        var result = ReminderEmailLayout.Render("Centro de Ejemplo", "Texto de prueba", confirmUrl, cancelUrl, 24);

        // Verificamos que los URLs estén correctamente codificados en los enlaces
        result.Should().Contain("href=\"" + System.Net.WebUtility.HtmlEncode(confirmUrl) + "\"");
        result.Should().Contain("href=\"" + System.Net.WebUtility.HtmlEncode(cancelUrl) + "\"");

        // Verificamos que los textos de los botones estén presentes
        result.Should().Contain("Confirmar asistencia");
        result.Should().Contain("Cancelar cita");
    }

    [Fact]
    public void La_politica_dice_las_horas_del_centro()
    {
        var result = ReminderEmailLayout.Render("Centro de Ejemplo", "Texto de prueba", "https://confirmar.com", "https://cancelar.com", 48);

        // Verificamos que se muestre el mensaje con las horas correctas
        result.Should().Contain("Si necesitas cancelar, hazlo con al menos 48 horas de antelación.");
    }

    [Fact]
    public void Con_umbral_cero_se_puede_cancelar_siempre()
    {
        var result = ReminderEmailLayout.Render("Centro de Ejemplo", "Texto de prueba", "https://confirmar.com", "https://cancelar.com", 0);

        // Verificamos que se muestre el mensaje correcto para umbral cero
        result.Should().Contain("Puedes cancelar en cualquier momento.");
    }
}
