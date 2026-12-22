using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace CadLink.Memorias.Proyecto;

// ============================================================================
//  EL ENCABEZADO Y EL PIE, EDITABLES
//
//  El formato de la empresa (sacado de la memoria Casa Thania Ramos) trae escritos el nombre
//  del ingeniero, su profesion, la empresa, la direccion, el telefono y la cedula. Para que
//  otro ingeniero use CadLink, esos textos se cambian por los de los datos de la memoria al
//  armar el Word (en los encabezados y pies) y al pintar la vista previa. Lo que se deja vacio
//  conserva el del formato.
// ============================================================================

public static class RotulosEmpresa
{
    public const string IngenieroModelo = "ROLANDO ORTIZ RAMOS";
    public const string ProfesionModelo = "INGENIERO CIVIL";
    public const string EmpresaModelo = "GRUPO INTEGRAL DE PROYECTOS Y CONSTRUCCIONES";
    public const string DireccionModelo = "1a. PRIV. 13 DE SEPT. No. 107\nCOL. VICENTE SUAREZ\nC.P. 68030, OAXACA OAX";
    public const string TelefonoModelo = "951 508 1309";
    public const string CedulaModelo = "1718634";

    /// <summary>El nombre del proyecto que trae el formato en el campo REF NOM del encabezado.</summary>
    public static readonly string[] ProyectosModelo = { "CASA HABITACIÓN THANIA RAMOS", "NOMBRE DEL PROYECTO" };

    private static readonly Regex Huecos = new(@"\s{3,}", RegexOptions.CultureInvariant);

    private static string O(string valor, string modelo) => string.IsNullOrWhiteSpace(valor) ? modelo : valor.Trim();

    public static string Ingeniero(DatosMemoria d) => O(d.Ingeniero, IngenieroModelo);

    public static string Profesion(DatosMemoria d) => O(d.Profesion, ProfesionModelo);

    public static string Empresa(DatosMemoria d) => O(d.Empresa, EmpresaModelo);

    public static string Telefono(DatosMemoria d) => O(d.Telefono, TelefonoModelo);

    public static string Cedula(DatosMemoria d) => O(d.Cedula, CedulaModelo);

    public static List<string> Direccion(DatosMemoria d) =>
        O(d.Direccion, DireccionModelo).Replace("\r\n", "\n").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();

    private static List<string> Lineas(string texto) => Huecos.Split(texto).Select(p => p.Trim()).Where(p => p.Length > 0).ToList();

    /// <summary>
    /// Lo que va en un renglon del encabezado o pie: los renglones nuevos si es el del nombre
    /// o el de la direccion; el texto con el telefono, la cedula, la empresa y el proyecto
    /// cambiados si no; o null si no cambia nada.
    /// </summary>
    public static List<string>? Reemplazo(string texto, DatosMemoria d)
    {
        var partes = Lineas(texto);
        var dirModelo = DireccionModelo.Split('\n');

        if (partes.SequenceEqual(new[] { IngenieroModelo, ProfesionModelo }))
        {
            var nuevo = new List<string> { Ingeniero(d), Profesion(d) };
            return nuevo.SequenceEqual(partes) ? null : nuevo;
        }

        if (partes.SequenceEqual(dirModelo))
        {
            var nueva = Direccion(d);
            return nueva.SequenceEqual(partes) ? null : nueva;
        }

        var t = texto;
        t = t.Replace(EmpresaModelo, Empresa(d), StringComparison.Ordinal);
        t = t.Replace(TelefonoModelo, Telefono(d), StringComparison.Ordinal);
        t = t.Replace("CED. PROF. " + CedulaModelo, "CED. PROF. " + Cedula(d), StringComparison.Ordinal);

        if (!string.IsNullOrWhiteSpace(d.Proyecto))
        {
            foreach (var p in ProyectosModelo)
            {
                t = t.Replace(p, d.Proyecto.Trim(), StringComparison.Ordinal);
            }
        }

        return t == texto ? null : new List<string> { t };
    }

    /// <summary>Cambia los textos de un encabezado o pie de Word. Devuelve si cambio algo.</summary>
    public static bool Aplicar(XDocument parte, DatosMemoria d)
    {
        XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        var cambio = false;

        // Los parrafos de mas adentro (los de los cuadros de texto), tambien los de la copia de
        // reserva (mc:Fallback), para que Word muestre lo mismo en cualquier version.
        foreach (var p in parte.Descendants(w + "p").Where(p => !p.Descendants(w + "p").Any()).ToList())
        {
            var ts = p.Descendants(w + "t").Where(t => t.Ancestors(w + "p").First() == p).ToList();

            if (ts.Count == 0)
            {
                continue;
            }

            // El renglon «PROYECTO: {REF NOM}»: el nombre va DENTRO del campo (su resultado), en
            // negritas como el resto del renglon. Antes todo el renglon se juntaba en el primer
            // texto, fuera del campo, y al actualizar los campos Word ponia el nombre dos veces.
            if (p.Descendants(w + "fldChar").Any() || p.Descendants(w + "fldSimple").Any())
            {
                cambio |= ProyectoEnCampo(p, ts, d);
                continue;
            }

            var texto = string.Concat(ts.Select(t => t.Value));
            var nuevo = Reemplazo(texto, d);

            if (nuevo is null)
            {
                continue;
            }

            // El primer texto se queda con todo (con su formato); los demas se vacian. Varios
            // renglones van separados con saltos de linea dentro del mismo run.
            var primero = ts[0];
            primero.Value = nuevo[0];
            primero.SetAttributeValue(XNamespace.Xml + "space", "preserve");

            foreach (var t in ts.Skip(1))
            {
                t.Value = string.Empty;
            }

            var ultimo = primero;

            foreach (var linea in nuevo.Skip(1))
            {
                var br = new XElement(w + "br");
                var t = new XElement(w + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), linea);
                ultimo.AddAfterSelf(br, t);
                ultimo = t;
            }

            cambio = true;
        }

        return cambio;
    }

    /// <summary>
    /// Un renglon con campos (el del proyecto: «PROYECTO: » y el campo REF NOM): se cambia
    /// cada texto por separado, sin mover nada de lugar. El resultado del campo REF NOM queda
    /// con el nombre de esta memoria (o vacio si no tiene), asi se ve bien aunque Word no
    /// actualice los campos al abrir.
    /// </summary>
    private static bool ProyectoEnCampo(XElement p, List<XElement> ts, DatosMemoria d)
    {
        XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        var cambio = false;
        var nombre = (d.Proyecto ?? string.Empty).Trim();

        // Los textos que son el resultado de un campo REF NOM (entre «separate» y «end»).
        var resultadoNom = new HashSet<XElement>();
        var enCampo = false;
        var esNom = false;
        var enResultado = false;

        foreach (var r in p.Descendants(w + "r"))
        {
            if (r.Element(w + "fldChar") is { } fc)
            {
                switch ((string?)fc.Attribute(w + "fldCharType"))
                {
                    case "begin":
                        enCampo = true;
                        esNom = false;
                        enResultado = false;
                        break;
                    case "separate":
                        enResultado = enCampo;
                        break;
                    case "end":
                        enCampo = false;
                        enResultado = false;
                        break;
                }

                continue;
            }

            if (enCampo && !enResultado && r.Element(w + "instrText") is { } it && it.Value.Trim().StartsWith("REF NOM", StringComparison.OrdinalIgnoreCase))
            {
                esNom = true;
            }

            if (enResultado && esNom)
            {
                foreach (var t in r.Elements(w + "t"))
                {
                    resultadoNom.Add(t);
                }
            }
        }

        if (resultadoNom.Count > 0)
        {
            var primero = true;

            foreach (var t in ts.Where(resultadoNom.Contains))
            {
                var nuevo = primero ? nombre : string.Empty;
                primero = false;

                if (t.Value != nuevo)
                {
                    t.Value = nuevo;
                    t.SetAttributeValue(XNamespace.Xml + "space", "preserve");
                    cambio = true;
                }
            }
        }

        // Lo demas del renglon (fuera del campo), texto por texto.
        foreach (var t in ts.Where(t => !resultadoNom.Contains(t)))
        {
            if (Reemplazo(t.Value, d) is { Count: 1 } nuevo && nuevo[0] != t.Value)
            {
                t.Value = nuevo[0];
                t.SetAttributeValue(XNamespace.Xml + "space", "preserve");
                cambio = true;
            }
        }

        return cambio;
    }
}
