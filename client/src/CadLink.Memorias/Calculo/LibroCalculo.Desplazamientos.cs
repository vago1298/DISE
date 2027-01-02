using System.IO.Compression;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  LOS DESPLAZAMIENTOS LEIDOS DE ETABS O DE SAP2000, EN LA PARTE DE CADLINK DEL LIBRO
//
//  Lo que lee el boton «Leer desplazamientos de ETABS / SAP2000» de DESPLAZAMIENTOS HORIZONTALES (DesplazamientosDeEtabs) se
//  guarda en la copia de trabajo, en su propia parte de CadLink (customXml/itemN.xml, urn:cadlink:desplazamientos-etabs:1), junto a
//  las de las formulas forzadas y de los datos de CadLink (LibroCalculo.Forzar.cs y LibroCalculo.Datos.cs): nunca en una hoja ni en
//  la plantilla. Excel conserva la parte al abrir y guardar y no la muestra.
// ============================================================================

public sealed partial class LibroCalculo
{
    // Su itemID: uno fijo, distinto de los de las otras partes de CadLink.
    private const string IdDeLaParteDeDesplazamientos = "{5D2C9A41-7E3B-4F80-9C16-CAD1DE5B1A22}";

    private DesplazamientosDeEtabs? _desplazamientos;

    /// <summary>Los desplazamientos leidos de ETABS o de SAP2000 para esa hoja, o null si no se han leido.</summary>
    public DesplazamientosDeEtabs? DesplazamientosLeidos(string hoja) =>
        _desplazamientos is { } d && string.Equals(d.Hoja.Trim(), hoja.Trim(), StringComparison.OrdinalIgnoreCase) ? d : null;

    /// <summary>Los leidos, de la hoja que sea (solo hay una por libro).</summary>
    public DesplazamientosDeEtabs? DesplazamientosLeidos() => _desplazamientos;

    /// <summary>Pone (o con null, quita) lo leido. Cambia la version del calculo y queda por guardar.</summary>
    public void PonerDesplazamientosLeidos(DesplazamientosDeEtabs? d)
    {
        _desplazamientos = d;
        _version++;
        _cambiosSinGuardar = true;
    }

    private void LeerDesplazamientosLeidos(ZipArchive zip)
    {
        foreach (var e in zip.Entries)
        {
            if (EsParteDeDatos(e.FullName) && LeerParte(e) is { DocumentElement.NamespaceURI: DesplazamientosDeEtabs.Urn } doc
                && DesplazamientosDeEtabs.DeXml(doc) is { } d && Hoja(d.Hoja) is not null)
            {
                _desplazamientos = d;
                return;
            }
        }
    }

    /// <summary>Al guardar: la parte con lo leido (se agrega, se cambia si cambio, o sin nada leido se quita con todo lo suyo).</summary>
    internal static void PonerDesplazamientosLeidos(EscritorLibro.PartesNuevas partes, LibroCalculo libro) =>
        PonerParte(partes, DesplazamientosDeEtabs.Urn, IdDeLaParteDeDesplazamientos, libro._desplazamientos?.Xml());
}
