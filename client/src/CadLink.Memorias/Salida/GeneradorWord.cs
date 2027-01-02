using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Salida;

// ============================================================================
//  EXPORTAR LA MEMORIA A WORD (.docx EDITABLE)
//
//  Se parte de la PLANTILLA de la empresa (un .docx: la memoria modelo sirve tal cual). De
//  ella se conservan los estilos, el tema, la numeracion, los encabezados y pies de pagina
//  con sus logos y los tres apartados de pagina (portada, indice y cuerpo, con la numeracion
//  de paginas que empieza en 1). El cuerpo se reemplaza por el de esta memoria:
//
//    - portada con los datos del proyecto (el nombre lleva el marcador «NOM», que es el que
//      lee el encabezado de la plantilla con su campo REF NOM);
//    - indice de contenido e indice de figuras como CAMPOS de Word (TOC), que Word rellena
//      con los numeros de pagina al abrir el archivo;
//    - titulos con los estilos Titulo 1/2/3 de la plantilla, parrafos, viñetas y figuras
//      numeradas con SEQ (para el indice de figuras);
//    - los calculos de Excel como TABLAS DE WORD con su formato (fuentes, rellenos, bordes,
//      combinadas, anchos), no como imagenes: se pueden corregir en Word.
//
//  Todo con System.IO.Compression y XML a mano, sin el SDK de OpenXML, para que compile y se
//  pruebe sin NuGet. El orden de los elementos dentro de pPr, rPr, tcPr y tblPr NO es libre:
//  Word marca el archivo como dañado si se altera. Se sigue el del esquema (ECMA-376).
// ============================================================================

public static class GeneradorWord
{
    private const string W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private const string R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string Rels = "http://schemas.openxmlformats.org/package/2006/relationships";
    private const string TipoImagen = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/image";
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Las relaciones del documento que se conservan de la plantilla (por el final de su tipo).</summary>
    private static readonly string[] RelacionesQueSeQuedan =
    {
        "/styles", "/stylesWithEffects", "/settings", "/webSettings", "/fontTable", "/theme", "/numbering",
        "/footnotes", "/endnotes", "/header", "/footer", "/customXml", "/glossaryDocument",
    };

    /// <summary>
    /// El formato de la memoria de la empresa VA DENTRO DE CADLINK (recurso incrustado
    /// Formato/formato-memoria.docx): estilos, tema, encabezados y pies con los logos, margenes y
    /// apartados de pagina, sacados de la memoria Casa Thania Ramos, sin su contenido. No se
    /// abre ni se copia ninguna memoria existente: el documento se arma completo aqui.
    /// </summary>
    public const string RecursoFormato = "CadLink.Memorias.Formato.formato-memoria.docx";

    /// <summary>Hay formato de la empresa incrustado.</summary>
    public static bool HayFormatoEmpresa => typeof(GeneradorWord).Assembly.GetManifestResourceInfo(RecursoFormato) is not null;

    private static Dictionary<string, byte[]>? FormatoEmpresa()
    {
        using var s = typeof(GeneradorWord).Assembly.GetManifestResourceStream(RecursoFormato);

        if (s is null)
        {
            return null;
        }

        using var ms = new MemoryStream();
        s.CopyTo(ms);
        ms.Position = 0;
        return LeerPaquete(ms);
    }

    /// <summary>
    /// Escribe el .docx con el formato de la empresa. «plantilla» = otro .docx elegido por el
    /// usuario para tomar su formato en lugar del de la empresa; null = el de la empresa.
    /// </summary>
    public static void Escribir(MemoriaArmada doc, string rutaSalida, string? plantilla = null, bool formatoBasico = false)
    {
        var partes = formatoBasico
            ? PlantillaBasica()
            : plantilla is not null && File.Exists(plantilla)
                ? LeerPaquete(plantilla)
                : FormatoEmpresa() ?? PlantillaBasica();
        var paquete = new Paquete(partes);
        var bytes = paquete.Generar(doc);

        var carpeta = Path.GetDirectoryName(Path.GetFullPath(rutaSalida));

        if (!string.IsNullOrEmpty(carpeta))
        {
            Directory.CreateDirectory(carpeta);
        }

        // Si el Word anterior esta abierto, File.WriteAllBytes falla con un IOException que la
        // ventana traduce a «cierra el documento en Word».
        File.WriteAllBytes(rutaSalida, bytes);
    }

    /// <summary>
    /// Deja una plantilla limpia a partir de una memoria terminada: mismos estilos, encabezados
    /// y apartados, sin el contenido ni sus imagenes (la memoria modelo pesa 5 MB por las fotos).
    /// </summary>
    public static void LimpiarPlantilla(string origen, string destino)
    {
        var vacio = new MemoriaArmada { Datos = new Proyecto.DatosMemoria { Proyecto = "NOMBRE DEL PROYECTO" } };
        Escribir(vacio, destino, origen);
    }

    /// <summary>
    /// El encabezado y el pie de la portada, el indice y el cuerpo, para pintarlos en la vista
    /// previa igual que en el Word. «plantilla» = otro formato elegido; null = el de la empresa.
    /// </summary>
    public static IReadOnlyList<EncabezadoFormato?> Encabezados(string? plantilla = null)
    {
        Stream? Abrir()
        {
            if (plantilla is not null && File.Exists(plantilla))
            {
                return new FileStream(plantilla, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            }

            return typeof(GeneradorWord).Assembly.GetManifestResourceStream(RecursoFormato);
        }

        var lista = new List<EncabezadoFormato?>();

        for (var i = 0; i < 3; i++)
        {
            try
            {
                using var s = Abrir();
                lista.Add(s is null ? null : EncabezadoFormato.Leer(s, i));
            }
            catch (IOException)
            {
                lista.Add(null);
            }
        }

        return lista;
    }

    /// <summary>Lo que se deja libre debajo de una imagen que llena la hoja, pt (su espacio de 6 pt y el parrafo minimo, con holgura).</summary>
    public const double HolguraDeImagenPt = 14;

    /// <summary>
    /// Un parrafo que casi no mide (1 pt), para lo que Word necesita en un parrafo (un cambio de apartado, separar dos tablas)
    /// sin que se vaya solo a otra hoja.
    /// </summary>
    public const string ParrafoMinimo = "<w:spacing w:before=\"0\" w:after=\"0\" w:line=\"20\" w:lineRule=\"exact\"/><w:rPr><w:sz w:val=\"2\"/><w:szCs w:val=\"2\"/></w:rPr>";

    /// <summary>
    /// Como va la portada de un capitulo en el Word con esa plantilla (o la de la empresa): los renglones en blanco, la letra de la
    /// lista y lo que mide contra lo que cabe (ronda 23: siempre en una hoja). La vista previa la pone igual.
    /// </summary>
    public static DisenoMemoria.PortadaAcomodada PortadaDeCapitulo(BloqueTitulo t, string? plantilla = null)
    {
        ArgumentNullException.ThrowIfNull(t);
        var partes = plantilla is not null && File.Exists(plantilla) ? LeerPaquete(plantilla) : FormatoEmpresa();
        return partes is null
            ? DisenoMemoria.AcomodarPortada(t.Completo, t.Contenido.Select(c => (c.Nivel, c.Texto)).ToList(), EscalaTabla.AnchoUtilCartaPt, ArmadorMemoria.AltoUtilPt)
            : new Paquete(partes).Portada(t);
    }

    /// <summary>El ancho util de la pagina del cuerpo de la plantilla, en puntos.</summary>
    public static double AnchoUtilPt(string? plantilla = null)
    {
        try
        {
            var partes = plantilla is not null && File.Exists(plantilla) ? LeerPaquete(plantilla) : FormatoEmpresa();

            if (partes is null)
            {
                return EscalaTabla.AnchoUtilCartaPt;
            }

            var p = new Paquete(partes);
            return p.AnchoUtilTwips() / 20.0;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or System.Xml.XmlException)
        {
            return EscalaTabla.AnchoUtilCartaPt;
        }
    }

    private static Dictionary<string, byte[]> LeerPaquete(string ruta)
    {
        using var fs = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return LeerPaquete(fs);
    }

    private static Dictionary<string, byte[]> LeerPaquete(Stream fs)
    {
        var partes = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);

        try
        {
            using var zip = new ZipArchive(fs, ZipArchiveMode.Read);

            foreach (var e in zip.Entries)
            {
                if (e.FullName.EndsWith('/'))
                {
                    continue;
                }

                using var s = e.Open();
                using var ms = new MemoryStream();
                s.CopyTo(ms);
                partes[e.FullName.Replace('\\', '/')] = ms.ToArray();
            }
        }
        catch (InvalidDataException)
        {
            throw new InvalidDataException("La plantilla no es un documento de Word (.docx).");
        }

        if (!partes.ContainsKey("word/document.xml"))
        {
            throw new InvalidDataException("La plantilla no es un documento de Word: le falta word/document.xml.");
        }

        return partes;
    }

    // ======================================================================
    //  EL PAQUETE
    // ======================================================================

    private sealed class Paquete
    {
        private readonly Dictionary<string, byte[]> _partes;
        private readonly Dictionary<string, string> _estiloPorNombre = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _estilos = new(StringComparer.Ordinal);
        private readonly List<XElement> _secciones = new();
        private readonly List<(string Id, string Destino)> _imagenes = new();
        private readonly Dictionary<string, string> _imagenPorRuta = new(StringComparer.OrdinalIgnoreCase);
        private int _marcador = 100;
        private int _dibujo = 1000;

        public Paquete(Dictionary<string, byte[]> partes)
        {
            _partes = partes;
            LeerEstilos();
            LeerSecciones();
        }

        // ---------------------------------------------------------------- plantilla

        private static XDocument Xml(byte[] b)
        {
            using var ms = new MemoryStream(b);
            return XDocument.Load(ms, LoadOptions.PreserveWhitespace);
        }

        private void LeerEstilos()
        {
            if (!_partes.TryGetValue("word/styles.xml", out var b))
            {
                return;
            }

            XNamespace w = W;

            foreach (var s in Xml(b).Root!.Elements(w + "style"))
            {
                var id = (string?)s.Attribute(w + "styleId");
                var nombre = (string?)s.Element(w + "name")?.Attribute(w + "val");

                if (id is null)
                {
                    continue;
                }

                _estilos.Add(id);

                if (nombre is not null)
                {
                    _estiloPorNombre.TryAdd(nombre, id);
                }
            }
        }

        /// <summary>El id de un estilo por su nombre interno («heading 1»), o por su id; o null.</summary>
        private string? Estilo(string nombre, string? idAlterno = null)
        {
            if (_estiloPorNombre.TryGetValue(nombre, out var id))
            {
                return id;
            }

            return idAlterno is not null && _estilos.Contains(idAlterno) ? idAlterno : null;
        }

        private void LeerSecciones()
        {
            XNamespace w = W;
            var d = Xml(_partes["word/document.xml"]);

            foreach (var s in d.Descendants(w + "sectPr"))
            {
                // Los sectPr de un cambio registrado (sectPrChange) no son apartados.
                if (s.Parent?.Name.LocalName == "sectPrChange")
                {
                    continue;
                }

                _secciones.Add(new XElement(s));
            }

            if (_secciones.Count == 0)
            {
                _secciones.Add(XElement.Parse(
                    $"<w:sectPr xmlns:w=\"{W}\"><w:pgSz w:w=\"12240\" w:h=\"15840\"/>" +
                    "<w:pgMar w:top=\"1440\" w:right=\"1077\" w:bottom=\"1440\" w:left=\"1077\" w:header=\"567\" w:footer=\"851\" w:gutter=\"0\"/>" +
                    "<w:cols w:space=\"708\"/></w:sectPr>"));
            }
        }

        /// <summary>El apartado 0 = portada, 1 = indice, 2 = cuerpo. Con menos en la plantilla, se repite el ultimo.</summary>
        private XElement Seccion(int i)
        {
            if (_secciones.Count >= 3)
            {
                return i switch { 0 => _secciones[0], 1 => _secciones[1], _ => _secciones[^1] };
            }

            return _secciones[Math.Min(i, _secciones.Count - 1)];
        }

        public double AnchoUtilTwips()
        {
            XNamespace w = W;
            var s = Seccion(2);
            var ancho = Doble(s.Element(w + "pgSz")?.Attribute(w + "w")) ?? 12240;
            var mar = s.Element(w + "pgMar");
            var izq = Doble(mar?.Attribute(w + "left")) ?? 1077;
            var der = Doble(mar?.Attribute(w + "right")) ?? 1077;
            return Math.Max(2880, ancho - izq - der);
        }

        private double AltoUtilTwips()
        {
            XNamespace w = W;
            var s = Seccion(2);
            var alto = Doble(s.Element(w + "pgSz")?.Attribute(w + "h")) ?? 15840;
            var mar = s.Element(w + "pgMar");
            var arr = Doble(mar?.Attribute(w + "top")) ?? 1440;
            var aba = Doble(mar?.Attribute(w + "bottom")) ?? 1440;
            return Math.Max(2880, alto - arr - aba);
        }

        private static double? Doble(XAttribute? a) =>
            double.TryParse((string?)a, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : null;

        /// <summary>Apartados del cuerpo ya cerrados (las hojas de titulo llevan el suyo).</summary>
        private int _seccionesDelCuerpo;

        /// <summary>
        /// Donde termino el ultimo cambio de apartado en el texto del documento: si no se ha
        /// escrito nada despues, lo que sigue ya empieza apartado (y hoja) nuevo.
        /// </summary>
        private int _finDeApartado = -1;

        /// <summary>
        /// Un apartado del cuerpo, igual al del formato (encabezado, pie, margenes). Solo el
        /// primero lleva «empezar en 1»: los demas siguen la numeracion. Siempre alineado arriba (sin
        /// w:vAlign): las hojas de titulo se centran con su tabla flotante (TablaCentrada).
        /// </summary>
        private string SeccionCuerpo()
        {
            XNamespace w = W;
            var s = new XElement(Seccion(2));

            if (_seccionesDelCuerpo > 0)
            {
                s.Elements(w + "pgNumType").Remove();
            }

            s.Elements(w + "vAlign").Remove();
            _seccionesDelCuerpo++;
            return SeccionXml(s);
        }

        /// <summary>
        /// Cierra el apartado de lo que va antes de una hoja de titulo. Si eso acababa con un salto
        /// de pagina, el salto se quita: el cambio de apartado ya empieza hoja nueva, y con los
        /// dos quedaria una hoja en blanco.
        /// </summary>
        private void CerrarApartado(StringBuilder sb)
        {
            if (sb.Length == _finDeApartado)
            {
                return;
            }

            const string salto = "<w:r><w:br w:type=\"page\"/></w:r></w:p>";
            var texto = sb.Length >= 200 ? sb.ToString(sb.Length - 200, 200) : sb.ToString();

            if (texto.EndsWith("<w:p>" + salto, StringComparison.Ordinal))
            {
                sb.Length -= ("<w:p>" + salto).Length;
            }
            else if (texto.EndsWith(salto, StringComparison.Ordinal))
            {
                sb.Length -= salto.Length;
                sb.Append("</w:p>");
            }

            // El parrafo del cambio de apartado, minimo (ronda 23): si lo de arriba llena la hoja, no se va solo a la siguiente.
            sb.Append("<w:p><w:pPr>").Append(ParrafoMinimo).Append(SeccionCuerpo()).Append("</w:pPr></w:p>");
        }

        private static string SeccionXml(XElement s)
        {
            var copia = new XElement(s);
            XNamespace w = W;
            XNamespace r = R;
            copia.SetAttributeValue(XNamespace.Xmlns + "w", w.NamespaceName);
            copia.SetAttributeValue(XNamespace.Xmlns + "r", r.NamespaceName);
            return copia.ToString(SaveOptions.DisableFormatting | SaveOptions.OmitDuplicateNamespaces);
        }

        // ---------------------------------------------------------------- generar

        public byte[] Generar(MemoriaArmada doc)
        {
            var anchoUtil = AnchoUtilTwips();
            var cuerpo = new StringBuilder(256 * 1024);
            _seccionesDelCuerpo = 0;
            _finDeApartado = -1;

            if (!doc.SoloCuerpo)
            {
                Portada(cuerpo, doc);
                Indice(cuerpo, doc);
            }

            Cuerpo(cuerpo, doc, anchoUtil);

            var documento = new StringBuilder(cuerpo.Length + 4096);
            documento.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
            documento.Append("<w:document xmlns:w=\"").Append(W).Append("\" xmlns:r=\"").Append(R).Append('"')
                .Append(" xmlns:wp=\"http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing\"")
                .Append(" xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\"")
                .Append(" xmlns:pic=\"http://schemas.openxmlformats.org/drawingml/2006/picture\"")
                .Append(" xmlns:mc=\"http://schemas.openxmlformats.org/markup-compatibility/2006\"")
                .Append(" xmlns:wps=\"http://schemas.microsoft.com/office/word/2010/wordprocessingShape\"")
                .Append(" xmlns:w14=\"http://schemas.microsoft.com/office/word/2010/wordml\" mc:Ignorable=\"w14\">");
            documento.Append("<w:body>").Append(cuerpo).Append(SeccionCuerpo()).Append("</w:body></w:document>");

            // El encabezado y el pie con los datos del ingeniero y la empresa de esta memoria.
            foreach (var nombre in _partes.Keys.Where(k => System.Text.RegularExpressions.Regex.IsMatch(k, @"^word/(header|footer)\d*\.xml$")).ToList())
            {
                var x = Xml(_partes[nombre]);

                if (Proyecto.RotulosEmpresa.Aplicar(x, doc.Datos))
                {
                    _partes[nombre] = Bytes(x);
                }
            }

            return Empaquetar(Encoding.UTF8.GetBytes(documento.ToString()), doc);
        }

        // ---- portada

        private void Portada(StringBuilder sb, MemoriaArmada doc)
        {
            // La portada de la memoria modelo: «MEMORIA DE CÁLCULO» en 36 pt, el proyecto en 18 pt,
            // los renglones INFO (proyecto, ubicacion, propietario, calculo, fecha) y abajo la
            // imagen grande del modelo, detras del texto.
            var d = doc.Datos;
            var info = Estilo("INFO", "INFO");

            sb.Append("<w:p/>");
            sb.Append("<w:p><w:pPr><w:jc w:val=\"center\"/></w:pPr>")
              .Append(Run("MEMORIA DE CÁLCULO", negrita: true, mediosPuntos: 72)).Append("</w:p>");

            // El nombre del proyecto lleva el marcador NOM: el encabezado lo repite en cada
            // pagina con su campo REF NOM.
            var id = _marcador++;
            sb.Append("<w:p><w:pPr><w:jc w:val=\"center\"/></w:pPr>")
              .Append("<w:bookmarkStart w:id=\"").Append(id.ToString(Inv)).Append("\" w:name=\"NOM\"/>")
              .Append(Run(d.Proyecto, negrita: true, mediosPuntos: 36))
              .Append("<w:bookmarkEnd w:id=\"").Append(id.ToString(Inv)).Append("\"/></w:p>");
            sb.Append("<w:p><w:pPr><w:jc w:val=\"center\"/></w:pPr></w:p>");

            var lineas = new List<string>();

            void Linea(string etiqueta, string valor)
            {
                if (!string.IsNullOrWhiteSpace(valor))
                {
                    lineas.Add(etiqueta + ": " + valor);
                }
            }

            Linea("PROYECTO", d.Proyecto);
            Linea("UBICACIÓN", d.Ubicacion);
            Linea("PROPIETARIO", d.Propietario);
            Linea("CALCULÓ", d.Calculo);
            Linea("FECHA", d.Fecha);

            if (lineas.Count == 0)
            {
                lineas.Add(string.Empty);
            }

            for (var i = 0; i < lineas.Count; i++)
            {
                sb.Append("<w:p><w:pPr>").Append(info is null ? string.Empty : $"<w:pStyle w:val=\"{A(info)}\"/>")
                  .Append(info is null ? "<w:spacing w:before=\"120\" w:after=\"120\"/><w:jc w:val=\"center\"/>" : string.Empty)
                  .Append("</w:pPr>");

                // La imagen va anclada al ultimo renglon, como en la memoria modelo.
                if (i == lineas.Count - 1 && doc.ImagenPortada is { } img)
                {
                    sb.Append(ImagenDePortada(img));
                }

                sb.Append(Run(lineas[i], negrita: info is null)).Append("</w:p>");
            }

            sb.Append("<w:p><w:pPr>").Append(SeccionXml(Seccion(0))).Append("</w:pPr></w:p>");
        }

        /// <summary>
        /// La imagen de la portada: flotante detras del texto, centrada en el ancho de la pagina,
        /// en la misma caja que en la memoria modelo (11.4 x 11.9 cm), sin deformarla.
        /// </summary>
        private string ImagenDePortada(string ruta)
        {
            var rid = RegistrarImagen(ruta);

            if (rid is null)
            {
                return string.Empty;
            }

            var (px, py) = MedidasImagen.Pixeles(_partes["word/" + _imagenes.First(x => x.Id == rid).Destino]);

            if (px <= 0 || py <= 0)
            {
                (px, py) = (659, 688);
            }

            const double cajaX = 4488873, cajaY = 4686411;
            var k = Math.Min(cajaX / px, cajaY / py);
            var cx = (long)(px * k);
            var cy = (long)(py * k);
            var x = (long)Math.Max(0, ((AnchoUtilTwips() * 635) - cx) / 2);
            var dib = _dibujo++;

            return "<w:r><w:rPr><w:noProof/></w:rPr><w:drawing>" +
                   "<wp:anchor distT=\"0\" distB=\"0\" distL=\"114300\" distR=\"114300\" simplePos=\"0\" relativeHeight=\"251659264\" " +
                   "behindDoc=\"1\" locked=\"0\" layoutInCell=\"1\" allowOverlap=\"1\">" +
                   "<wp:simplePos x=\"0\" y=\"0\"/>" +
                   $"<wp:positionH relativeFrom=\"margin\"><wp:posOffset>{x.ToString(Inv)}</wp:posOffset></wp:positionH>" +
                   "<wp:positionV relativeFrom=\"paragraph\"><wp:posOffset>152722</wp:posOffset></wp:positionV>" +
                   $"<wp:extent cx=\"{cx.ToString(Inv)}\" cy=\"{cy.ToString(Inv)}\"/>" +
                   "<wp:effectExtent l=\"0\" t=\"0\" r=\"0\" b=\"0\"/><wp:wrapNone/>" +
                   $"<wp:docPr id=\"{dib.ToString(Inv)}\" name=\"Portada\"/>" +
                   "<wp:cNvGraphicFramePr><a:graphicFrameLocks noChangeAspect=\"1\"/></wp:cNvGraphicFramePr>" +
                   "<a:graphic><a:graphicData uri=\"http://schemas.openxmlformats.org/drawingml/2006/picture\"><pic:pic>" +
                   $"<pic:nvPicPr><pic:cNvPr id=\"{dib.ToString(Inv)}\" name=\"portada\"/><pic:cNvPicPr/></pic:nvPicPr>" +
                   $"<pic:blipFill><a:blip r:embed=\"{rid}\"/><a:stretch><a:fillRect/></a:stretch></pic:blipFill>" +
                   $"<pic:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"{cx.ToString(Inv)}\" cy=\"{cy.ToString(Inv)}\"/></a:xfrm>" +
                   "<a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></pic:spPr>" +
                   "</pic:pic></a:graphicData></a:graphic></wp:anchor></w:drawing></w:r>";
        }

        /// <summary>Mete la imagen en el paquete (una sola vez por archivo) y devuelve su relacion, o null.</summary>
        private string? RegistrarImagen(string ruta)
        {
            if (_imagenPorRuta.TryGetValue(ruta, out var ya))
            {
                return ya;
            }

            var ext = Path.GetExtension(ruta).TrimStart('.').ToLowerInvariant();

            if (ext == "jpeg")
            {
                ext = "jpg";
            }

            if (ext is not ("png" or "jpg" or "gif" or "bmp" or "tif" or "tiff" or "emf" or "wmf"))
            {
                return null;
            }

            byte[] datos;

            try
            {
                datos = File.ReadAllBytes(ruta);
            }
            catch (IOException)
            {
                return null;
            }

            var rid = RegistrarDatos(datos, ext);
            _imagenPorRuta[ruta] = rid;
            return rid;
        }

        /// <summary>Mete en el paquete una imagen hecha aqui (el EMF de un diagrama) y devuelve su relacion.</summary>
        private string RegistrarDatos(byte[] datos, string ext)
        {
            var rid = "rIdClk" + (_imagenes.Count + 1).ToString(Inv);
            var destino = $"media/clk{_imagenes.Count + 1}.{ext}";
            _partes["word/" + destino] = datos;
            _imagenes.Add((rid, destino));
            return rid;
        }

        // ---- indices

        private void Indice(StringBuilder sb, MemoriaArmada doc)
        {
            var titTdc = Estilo("TOC Heading", "TtuloTDC");
            var titCar = _estilos.Contains("Ttulo1Car") ? "Ttulo1Car" : null;
            sb.Append("<w:p><w:pPr>").Append(titTdc is null ? string.Empty : $"<w:pStyle w:val=\"{A(titTdc)}\"/>").Append("</w:pPr>")
              .Append(titCar is null
                  ? Run("Contenido", negrita: true, mediosPuntos: 44, color: "002060")
                  : $"<w:r><w:rPr><w:rStyle w:val=\"{titCar}\"/></w:rPr><w:t>Contenido</w:t></w:r>")
              .Append("</w:p>");

            // El resultado guardado del campo son los mismos titulos sin numero de pagina: si
            // quien abre el archivo no acepta actualizar los campos, el indice ya se lee.
            var entradas = doc.Indice.Select(t => (Nivel: t.Nivel, Texto: t.Numero + (t.Nivel == 1 ? ". " : " ") + t.Texto)).ToList();
            Campo(sb, " TOC \\o \"1-3\" \\h \\z \\u ", entradas, n => Estilo($"toc {n}", $"TDC{n}"));

            // El indice de figuras, como en la memoria: en hoja aparte, con su titulo en el estilo
            // Fuerte y las figuras con el estilo «Tabla de ilustraciones». Va siempre, aunque
            // todavia no haya figuras: Word lo llena al actualizar los campos.
            sb.Append("<w:p><w:r><w:br w:type=\"page\"/></w:r></w:p>");
            sb.Append("<w:p>").Append(RunFuerte("ÍNDICE DE FIGURAS")).Append("</w:p>");
            var figuras = doc.Figuras.Select(f => (Nivel: 0, Texto: $"Fig. {f.Numero} {f.Pie}")).ToList();

            if (figuras.Count == 0)
            {
                figuras.Add((0, "Todavía no hay figuras. Al agregarlas, Word las lista aquí al actualizar los campos."));
            }

            Campo(sb, " TOC \\h \\z \\c \"Fig\" ", figuras, _ => Estilo("table of figures", "Tabladeilustraciones"));

            sb.Append("<w:p><w:pPr>").Append(SeccionXml(Seccion(1))).Append("</w:pPr></w:p>");
            _finDeApartado = sb.Length;
        }

        /// <summary>Un campo de Word de varios parrafos (TOC) con su resultado guardado.</summary>
        private void Campo(StringBuilder sb, string instruccion, List<(int Nivel, string Texto)> entradas, Func<int, string?> estilo)
        {
            if (entradas.Count == 0)
            {
                entradas = new List<(int, string)> { (1, "Haz clic derecho y elige «Actualizar campo» para generar el índice.") };
            }

            for (var i = 0; i < entradas.Count; i++)
            {
                var (nivel, texto) = entradas[i];
                var st = estilo(Math.Max(1, nivel));
                sb.Append("<w:p><w:pPr>").Append(st is null ? string.Empty : $"<w:pStyle w:val=\"{A(st)}\"/>").Append("</w:pPr>");

                if (i == 0)
                {
                    // w:dirty: Word vuelve a calcular el campo al abrir.
                    sb.Append("<w:r><w:fldChar w:fldCharType=\"begin\" w:dirty=\"true\"/></w:r>")
                      .Append("<w:r><w:instrText xml:space=\"preserve\">").Append(T(instruccion)).Append("</w:instrText></w:r>")
                      .Append("<w:r><w:fldChar w:fldCharType=\"separate\"/></w:r>");
                }

                sb.Append(Run(texto));

                if (i == entradas.Count - 1)
                {
                    sb.Append("<w:r><w:fldChar w:fldCharType=\"end\"/></w:r>");
                }

                sb.Append("</w:p>");
            }
        }

        // ---- cuerpo

        private void Cuerpo(StringBuilder sb, MemoriaArmada doc, double anchoUtilTwips)
        {
            var vineta = Estilo("List Paragraph", "Prrafodelista");
            var pie = Estilo("Title", "Ttulo");
            var primero = true;

            // Tras una hoja de titulo (que termina en salto de pagina) lo que sigue ya esta en hoja nueva.
            _hojaNueva = true;
            var cuerpo = doc.Cuerpo;

            _separadorPendiente = false;

            for (var i = 0; i < cuerpo.Count; i++)
            {
                // Despues de una tabla, todo lo que no es otra tabla empieza con un parrafo: ese la separa (ronda 25). Los avisos no
                // escriben nada.
                var separa = _separadorPendiente && cuerpo[i] is not (BloqueTabla or BloqueTablaDelModelo or BloqueAviso);

                if (separa)
                {
                    _separadorPendiente = false;
                }

                var largo = sb.Length;

                switch (cuerpo[i])
                {
                    case BloqueTitulo t:
                        // Una seccion sin contenido propio seguida de su primera subseccion no tiene
                        // hoja de titulo: sale arriba de la de la subseccion (2.1 + 2.1.1).
                        if (t.Nivel == 2 && i + 1 < cuerpo.Count && cuerpo[i + 1] is BloqueTitulo { Nivel: 3, PegadoAlPadre: true } hija)
                        {
                            HojaDeTitulo(sb, hija, t);
                            i++;
                        }
                        else if (t.Nivel == 1)
                        {
                            PortadaDeCapitulo(sb, t, primero);
                        }
                        else
                        {
                            HojaDeTitulo(sb, t, null);
                        }

                        primero = false;
                        break;
                    case BloqueParrafo p:
                        Parrafo(sb, p, vineta, _hojaNueva);
                        _hojaNueva = p.Tipo == TipoParrafo.SaltoDePagina;
                        break;
                    case BloqueImagen im:
                        Imagen(sb, im, pie, anchoUtilTwips);
                        _hojaNueva = false;
                        break;
                    case BloqueDiagrama dg:
                        Diagrama(sb, dg, pie, anchoUtilTwips);
                        _hojaNueva = false;
                        break;
                    case BloqueCroquis cq:
                        Croquis(sb, cq, anchoUtilTwips);
                        _hojaNueva = false;
                        break;
                    case BloqueHojaComoImagen hi:
                        PedazoComoImagen(sb, hi, anchoUtilTwips);
                        _hojaNueva = false;
                        break;
                    case BloqueDibujo db:
                        Dibujo(sb, db, pie, anchoUtilTwips);
                        _hojaNueva = false;
                        break;
                    case BloqueDibujoDeTrabe dt:
                        Trabe(sb, dt, pie, anchoUtilTwips);
                        _hojaNueva = false;
                        break;
                    case BloqueTabla bt:
                        // Una tabla sin renglones no escribe nada: tampoco su hoja nueva (un salto sin nada detras dejaba una hoja en blanco).
                        if (bt.Tabla.Filas.Count == 0 || bt.Tabla.AnchosPt.Count == 0)
                        {
                            break;
                        }

                        if (bt.SaltoAntes && !_hojaNueva)
                        {
                            // El parrafo de «empezar en hoja nueva» es tambien el que la separa de la tabla de antes.
                            _separadorPendiente = false;
                            HojaNuevaAntes(sb);
                        }

                        SepararDeLaTabla(sb);
                        _separadorPendiente = Tabla(sb, bt.Tabla, anchoUtilTwips);
                        _hojaNueva = false;
                        break;
                    case BloqueImagenCalculo ic:
                        // La hoja nueva va en el parrafo de la imagen (pageBreakBefore), no en uno suelto antes (ronda 23).
                        ImagenCalculo(sb, ic, anchoUtilTwips, ic.SaltoAntes && !_hojaNueva);
                        _hojaNueva = false;
                        break;
                    case BloqueCopia c:
                        Copia(sb, c);
                        break;
                    case BloqueTablaDelModelo tm:
                        // Ronda 26: una tabla de ETABS de 2.1.2; entre dos, un renglon en blanco.
                        if (tm.EspacioAntes && _separadorPendiente)
                        {
                            sb.Append("<w:p><w:pPr><w:spacing w:before=\"0\" w:after=\"0\"/></w:pPr></w:p>");
                            _separadorPendiente = false;
                        }

                        SepararDeLaTabla(sb);
                        EstadosDeCargaEnLaMemoria.Word(sb, tm, anchoUtilTwips / 20.0);
                        _separadorPendiente = true;
                        _hojaNueva = false;
                        break;
                    case BloqueAviso:
                        // Los avisos son para quien edita; no salen en el documento.
                        break;
                }

                // Lo que no escribio nada (una imagen que no se encontro) no separa.
                if (separa && sb.Length == largo)
                {
                    _separadorPendiente = true;
                }
            }

            // El documento no acaba en una tabla: un parrafo minimo antes del apartado final.
            SepararDeLaTabla(sb);
        }

        /// <summary>
        /// Los calculos como imagen, como en la memoria modelo: centrada, sin pie, al ancho del
        /// rango en Excel (o al de la pagina, si es mas ancho).
        /// </summary>
        private void ImagenCalculo(StringBuilder sb, BloqueImagenCalculo ic, double anchoUtilTwips, bool hojaNueva = false)
        {
            // El dibujo vectorial de Excel (EMF), si se guardo junto al PNG: nitido con cualquier
            // zoom y al imprimir (ImagenVectorial). Las medidas salen del PNG, que es el mismo
            // rango; asi la pagina queda igual que antes.
            var emf = ImagenVectorial.Hermana(ic.Ruta);
            var rid = RegistrarImagen(emf ?? ic.Ruta);

            if (rid is null)
            {
                return;
            }

            var (px, py) = MedidasImagen.Pixeles(_partes["word/" + _imagenes.First(x => x.Id == rid).Destino]);

            if (emf is not null)
            {
                try
                {
                    (px, py) = MedidasImagen.Pixeles(File.ReadAllBytes(ic.Ruta));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Sin el PNG: las medidas del EMF (su tamaño en el papel).
                }
            }

            if (px <= 0 || py <= 0)
            {
                return;
            }

            // Al ancho de la hoja, como en la memoria modelo (las hojas de calculo abarcan toda
            // la hoja; si son largas, ya vienen partidas en pedazos de una pagina). A lo alto,
            // lo que se usa para partirlas (ArmadorMemoria.AltoUtilPt): asi el primer pedazo
            // cabe debajo del titulo de su seccion y no se va solo a la pagina siguiente
            // dejando el titulo abandonado. Un pedazo que se paso un poco (la grafica del
            // cortante basal) sale apenas mas angosto.
            // La parte de un pedazo con celdas en blanco (un bloque que no aplica) mide solo lo suyo, a la misma escala.
            var parte = ic.Fraccion is > 0 and < 0.999;
            var anchoEmu = anchoUtilTwips * 635 * (parte ? ic.Fraccion : 1);
            var altoEmu = anchoEmu * py / px;
            var maxY = AltoMaximoDeImagenPt() * 12700.0;

            if (altoEmu > maxY)
            {
                anchoEmu *= maxY / altoEmu;
                altoEmu = maxY;
            }

            var cx = (long)anchoEmu;
            var cy = (long)altoEmu;
            var dib = _dibujo++;

            // Sin el dibujo vectorial va el PNG (a unos 400 ppp al ancho de la hoja): con sus ppp los de lo que
            // mide aqui (pixeles / pulgadas; 914400 EMU = 1 pulgada), para que nadie lo tome por uno de 96 ppp.
            var parteImagen = "word/" + _imagenes.First(x => x.Id == rid).Destino;

            if (emf is null && parteImagen.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && cx > 0)
            {
                _partes[parteImagen] = MedidasImagen.ConResolucion(_partes[parteImagen], px / (cx / 914400.0));
            }

            sb.Append("<w:p><w:pPr>").Append(hojaNueva ? "<w:pageBreakBefore/>" : string.Empty).Append("<w:spacing w:before=\"60\" w:after=\"60\"/>")
              .Append(parte
                  ? $"<w:ind w:left=\"{Math.Round(ic.Margen * anchoUtilTwips).ToString(Inv)}\"/><w:jc w:val=\"left\"/>"
                  : "<w:jc w:val=\"center\"/>")
              .Append("</w:pPr><w:r><w:drawing>")
              .Append("<wp:inline distT=\"0\" distB=\"0\" distL=\"0\" distR=\"0\">")
              .Append("<wp:extent cx=\"").Append(cx.ToString(Inv)).Append("\" cy=\"").Append(cy.ToString(Inv)).Append("\"/>")
              .Append("<wp:effectExtent l=\"0\" t=\"0\" r=\"0\" b=\"0\"/>")
              .Append("<wp:docPr id=\"").Append(dib.ToString(Inv)).Append("\" name=\"").Append(A(ic.Hoja)).Append("\"/>")
              .Append("<wp:cNvGraphicFramePr><a:graphicFrameLocks noChangeAspect=\"1\"/></wp:cNvGraphicFramePr>")
              .Append("<a:graphic><a:graphicData uri=\"http://schemas.openxmlformats.org/drawingml/2006/picture\"><pic:pic>")
              .Append("<pic:nvPicPr><pic:cNvPr id=\"").Append(dib.ToString(Inv)).Append("\" name=\"calculo\"/><pic:cNvPicPr/></pic:nvPicPr>")
              .Append("<pic:blipFill><a:blip r:embed=\"").Append(rid).Append("\"/><a:stretch><a:fillRect/></a:stretch></pic:blipFill>")
              .Append("<pic:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"").Append(cx.ToString(Inv)).Append("\" cy=\"").Append(cy.ToString(Inv)).Append("\"/></a:xfrm>")
              .Append("<a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></pic:spPr>")
              .Append("</pic:pic></a:graphicData></a:graphic></wp:inline></w:drawing></w:r></w:p>");
        }

        private bool _hojaNueva;

        /// <summary>
        /// Acaba de ir una tabla y todavia no hay un parrafo despues (ronda 25). Antes cada tabla llevaba su parrafo vacio de 4 pt
        /// detras y, si el pedazo seguia en hoja nueva, otro con el salto: cuando la tabla llenaba la hoja, el vacio caia solo arriba de
        /// la siguiente y el salto dejaba esa hoja en blanco («cuando coloques el cálculo del momento torsionante no dejes una hoja en
        /// blanco entre hojas»). Ahora el parrafo que sigue a la tabla es el de lo que viene (el de su hoja nueva, el del cambio de
        /// apartado, el de una imagen); solo entre dos tablas pegadas va uno minimo (Word junta dos tablas sin parrafo en medio).
        /// </summary>
        private bool _separadorPendiente;

        private void SepararDeLaTabla(StringBuilder sb)
        {
            if (_separadorPendiente)
            {
                sb.Append("<w:p><w:pPr>").Append(ParrafoMinimo).Append("</w:pPr></w:p>");
                _separadorPendiente = false;
            }
        }

        /// <summary>
        /// Lo mas alto que va una imagen de los calculos, pt: lo que cabe en la hoja del cuerpo
        /// menos sus 6 pt de espacio y un renglon de holgura (ParrafoMinimo). Antes llegaba a ArmadorMemoria.AltoUtilPt justo: con su
        /// espacio la imagen ya no cabia y el parrafo que seguia (el del salto de pagina, o el del cambio de apartado) se iba solo a
        /// la hoja siguiente y dejaba una hoja en blanco (ronda 23: «en la revisión de cortante basal en Word no deje una hoja en
        /// blanco entre una hoja de cálculo y otra»).
        /// </summary>
        public double AltoMaximoDeImagenPt() => Math.Min(AltoUtilTwips() / 20.0 * 0.95, AltoDelCuerpoPt() - HolguraDeImagenPt);

        /// <summary>
        /// Lo que sigue empieza en hoja nueva: un parrafo minimo con pageBreakBefore (el «empezar en hoja nueva» de Word, que no agrega
        /// hoja si ya esta arriba de una). Antes era un parrafo con un salto de pagina (w:br): si lo de antes llenaba la hoja, ese parrafo
        /// caia arriba de la siguiente y su salto dejaba esa hoja en blanco (ronda 23).
        /// </summary>
        private static void HojaNuevaAntes(StringBuilder sb) =>
            sb.Append("<w:p><w:pPr><w:pageBreakBefore/>").Append(ParrafoMinimo).Append("</w:pPr></w:p>");

        /// <summary>
        /// El subtitulo de una copia del libro dentro de su seccion («Trabe T-2 (25 × 50 cm)»): en negritas, azul
        /// marino, con una raya abajo, pegado a lo que sigue y sin estilo de titulo (no entra al indice). La segunda
        /// copia y las que siguen empiezan en hoja nueva. Lleva el marcador de su seccion, para saltar a ella.
        /// </summary>
        private void Copia(StringBuilder sb, BloqueCopia c)
        {
            var id = _marcador++;
            // El orden de pPr es el del esquema: keepNext, pageBreakBefore, pBdr, spacing.
            sb.Append("<w:p><w:pPr><w:keepNext/>");

            if (c.SaltoAntes && !_hojaNueva)
            {
                sb.Append("<w:pageBreakBefore/>");
            }

            sb.Append("<w:pBdr><w:bottom w:val=\"single\" w:sz=\"8\" w:space=\"1\" w:color=\"002060\"/></w:pBdr>")
              .Append("<w:spacing w:before=\"0\" w:after=\"160\"/></w:pPr>")
              .Append("<w:bookmarkStart w:id=\"").Append(id.ToString(Inv)).Append("\" w:name=\"_Sec_").Append(A(c.Id)).Append("\"/>")
              .Append(Run(c.Texto, negrita: true, mediosPuntos: 26, color: "002060"))
              .Append("<w:bookmarkEnd w:id=\"").Append(id.ToString(Inv)).Append("\"/></w:p>");
            _hojaNueva = false;
        }

        private string RunFuerte(string texto)
        {
            var fuerte = Estilo("Strong", "Fuerte");
            return fuerte is null
                ? Run(texto, negrita: true)
                : $"<w:r><w:rPr><w:rStyle w:val=\"{A(fuerte)}\"/></w:rPr><w:t xml:space=\"preserve\">{T(texto)}</w:t></w:r>";
        }

        /// <summary>Un titulo con su estilo de la plantilla y su marcador (para el indice y para saltar a el).</summary>
        private void Encabezado(StringBuilder sb, BloqueTitulo t, int nivelEstilo, string pPrExtra, string? color = null)
        {
            var st = Estilo($"heading {nivelEstilo}", $"Ttulo{nivelEstilo}");
            var id = _marcador++;
            sb.Append("<w:p><w:pPr>");

            if (st is not null)
            {
                sb.Append("<w:pStyle w:val=\"").Append(A(st)).Append("\"/>");
            }
            else
            {
                sb.Append("<w:keepNext/><w:spacing w:before=\"240\" w:after=\"120\"/>");
            }

            sb.Append(pPrExtra);

            if (st is null)
            {
                sb.Append("<w:outlineLvl w:val=\"").Append((nivelEstilo - 1).ToString(Inv)).Append("\"/>");
            }

            sb.Append("</w:pPr>")
              .Append("<w:bookmarkStart w:id=\"").Append(id.ToString(Inv)).Append("\" w:name=\"_Sec_").Append(A(t.Id)).Append("\"/>")
              .Append(st is null
                  ? Run(t.Completo, negrita: true, mediosPuntos: nivelEstilo switch { 1 => 44, 2 => 40, _ => 32 }, color: color ?? "002060")
                  : Run(t.Completo, color: color))
              .Append("<w:bookmarkEnd w:id=\"").Append(id.ToString(Inv)).Append("\"/></w:p>");
        }

        private static string Blancos(int n) => string.Concat(Enumerable.Repeat("<w:p/>", n));

        /// <summary>
        /// La portada del capitulo, como en la memoria modelo: la barra azul a la izquierda, el
        /// titulo a media hoja y la lista escalonada de sus secciones; despues, hoja nueva.
        /// Siempre en una sola hoja (ronda 23): cada renglon sin el espacio de despues del formato, a
        /// interlineado sencillo (como la vista previa), pegado al siguiente (keepNext, keepLines) y,
        /// si la lista es larga, con menos renglones en blanco y la letra mas chica
        /// (DisenoMemoria.AcomodarPortada, contra el alto util de la hoja).
        /// </summary>
        private void PortadaDeCapitulo(StringBuilder sb, BloqueTitulo t, bool primero)
        {
            var acomodo = Portada(t);
            const string junto = "<w:keepNext/><w:keepLines/>";
            const string sencillo = "<w:spacing w:before=\"0\" w:after=\"0\" w:line=\"240\" w:lineRule=\"auto\"/>";
            sb.Append("<w:p><w:pPr>").Append(junto);

            if (!primero && !_hojaNueva)
            {
                sb.Append("<w:pageBreakBefore/>");
            }

            sb.Append(sencillo).Append("</w:pPr>").Append(BarraLateral()).Append("</w:p>");
            sb.Append(string.Concat(Enumerable.Repeat("<w:p><w:pPr>" + junto + sencillo + "</w:pPr></w:p>", acomodo.Blancos)));
            Encabezado(sb, t, 1, $"{junto}<w:ind w:firstLine=\"{DisenoMemoria.CapituloPrimeraLinea.ToString(Inv)}\"/>");
            sb.Append("<w:p><w:pPr>").Append(junto).Append(sencillo).Append("</w:pPr></w:p>");

            var seccion = 0;

            foreach (var (nivel, texto, clave) in t.Contenido)
            {
                var r = DisenoMemoria.Renglon(clave, nivel, nivel <= 2 ? seccion++ : seccion);
                sb.Append("<w:p><w:pPr>").Append(junto).Append(sencillo).Append(Sangria(r.Izquierda, r.Derecha, r.PrimeraLinea, r.Colgante))
                  .Append("<w:jc w:val=\"").Append(r.Jc).Append("\"/></w:pPr>")
                  .Append(Run(texto + ".", negrita: true, mediosPuntos: acomodo.MediosPuntos(nivel), color: "002060")).Append("</w:p>");
            }

            sb.Append("<w:p><w:r><w:br w:type=\"page\"/></w:r></w:p>");
            _hojaNueva = true;
        }

        /// <summary>Lo que cabe a lo alto de la hoja del cuerpo, pt: el de la plantilla, sin pasar del que queda bajo el encabezado (ArmadorMemoria.AltoUtilPt).</summary>
        public double AltoDelCuerpoPt() => Math.Min(AltoUtilTwips() / 20.0, ArmadorMemoria.AltoUtilPt);

        /// <summary>Como va la portada del capitulo en esta plantilla (una sola hoja; DisenoMemoria.AcomodarPortada).</summary>
        public DisenoMemoria.PortadaAcomodada Portada(BloqueTitulo t) =>
            DisenoMemoria.AcomodarPortada(t.Completo, t.Contenido.Select(c => (c.Nivel, c.Texto)).ToList(), AnchoUtilTwips() / 20.0, AltoDelCuerpoPt());

        /// <summary>
        /// La hoja de titulo de una seccion o subseccion: barra, el renglon de arriba, barra, el
        /// titulo centrado, barra; y el contenido en la hoja siguiente. «padre» = la seccion
        /// que va arriba como titulo (2.1 + 2.1.1); null = arriba va el rotulo.
        /// </summary>
        private void HojaDeTitulo(StringBuilder sb, BloqueTitulo t, BloqueTitulo? padre)
        {
            var barras = DisenoMemoria.Barras(t.Nivel, padre is not null);

            // La hoja de titulo es un apartado propio (el encabezado, el pie y la numeracion siguen igual) y lo
            // que lleva va en una tabla flotante sin bordes, centrada a lo alto y a lo ancho de los margenes
            // (TablaCentrada): asi Word la pone a media hoja, como la vista previa, en pantalla, al imprimir y en
            // el PDF. Antes el apartado llevaba la alineacion vertical centrada (w:vAlign), pero en el Word del
            // usuario la hoja salia arriba; y con un renglon alto para bajarla no siempre quedaba al centro.
            CerrarApartado(sb);
            TablaCentrada(sb);
            sb.Append("<w:p>").Append(BarraRoja(barras[0])).Append("</w:p><w:p/>");

            if (padre is not null)
            {
                Encabezado(sb, padre, 2, $"<w:ind w:firstLine=\"{DisenoMemoria.SeccionPegadaPrimeraLinea}\"/><w:jc w:val=\"left\"/>");
            }
            else if (t.Nivel <= 2)
            {
                var lista = Estilo("List Paragraph", "Prrafodelista");
                sb.Append("<w:p><w:pPr>").Append(lista is null ? string.Empty : $"<w:pStyle w:val=\"{A(lista)}\"/>")
                  .Append(Sangria(DisenoMemoria.RotuloIzquierda, 0, 0, DisenoMemoria.RotuloColgante)).Append("</w:pPr>")
                  .Append(RunFuerte(t.Rotulo)).Append("</w:p>");
            }
            else
            {
                sb.Append("<w:p><w:pPr>").Append(Sangria(0, 0, DisenoMemoria.SeccionArribaPrimeraLinea, 0)).Append("</w:pPr>")
                  .Append(RunFuerte(t.Rotulo)).Append("</w:p>");
            }

            sb.Append("<w:p>").Append(BarraRoja(barras[1])).Append("</w:p><w:p/>");
            Encabezado(sb, t, t.Nivel, "<w:jc w:val=\"center\"/>", t.Nivel >= 3 ? "002060" : null);

            // La ultima barra va en su propio renglon, debajo del titulo (como en la vista previa), para que el
            // alto de la tabla, que Word centra, sea el de todo lo que se ve.
            sb.Append("<w:p>").Append(BarraRoja(barras[2])).Append("</w:p>");
            sb.Append("</w:tc></w:tr></w:tbl>");

            // El fin del apartado: un renglon minimo (la tabla flotante necesita un parrafo despues, en su hoja).
            sb.Append("<w:p><w:pPr><w:spacing w:before=\"0\" w:after=\"0\" w:line=\"20\" w:lineRule=\"exact\"/>")
              .Append("<w:rPr><w:sz w:val=\"2\"/><w:szCs w:val=\"2\"/></w:rPr>")
              .Append(SeccionCuerpo()).Append("</w:pPr></w:p>");
            _hojaNueva = true;
            _finDeApartado = sb.Length;
        }

        /// <summary>
        /// Abre la tabla de una hoja de titulo (hasta dentro de su celda; la cierra quien la llama): una sola celda,
        /// sin bordes ni margenes de celda, del ancho util, flotante y centrada respecto a los margenes
        /// (w:tblpPr con tblpXSpec y tblpYSpec «center»). Word calcula su alto con lo que lleva y la pone a media
        /// hoja; no depende de cuantos renglones tenga el titulo ni del alto del encabezado. Las barras rojas van
        /// en sus renglones (layoutInCell): se mueven con la tabla. Los titulos dentro de una tabla siguen en el
        /// indice (TOC \o) y con su marcador.
        /// </summary>
        private void TablaCentrada(StringBuilder sb)
        {
            var ancho = Math.Round(AnchoUtilTwips()).ToString(Inv);
            const string sinBorde = "w:val=\"nil\"";

            // El orden de tblPr es el del esquema: tblpPr, tblOverlap, tblW, tblBorders, tblLayout, tblCellMar.
            sb.Append("<w:tbl><w:tblPr>")
              .Append("<w:tblpPr w:leftFromText=\"0\" w:rightFromText=\"0\" w:topFromText=\"0\" w:bottomFromText=\"0\" ")
              .Append("w:vertAnchor=\"margin\" w:horzAnchor=\"margin\" w:tblpXSpec=\"center\" w:tblpYSpec=\"center\"/>")
              .Append("<w:tblOverlap w:val=\"never\"/>")
              .Append("<w:tblW w:w=\"").Append(ancho).Append("\" w:type=\"dxa\"/>")
              .Append("<w:tblBorders>")
              .Append($"<w:top {sinBorde}/><w:left {sinBorde}/><w:bottom {sinBorde}/><w:right {sinBorde}/><w:insideH {sinBorde}/><w:insideV {sinBorde}/>")
              .Append("</w:tblBorders>")
              .Append("<w:tblLayout w:type=\"fixed\"/>")
              .Append("<w:tblCellMar><w:top w:w=\"0\" w:type=\"dxa\"/><w:left w:w=\"0\" w:type=\"dxa\"/>")
              .Append("<w:bottom w:w=\"0\" w:type=\"dxa\"/><w:right w:w=\"0\" w:type=\"dxa\"/></w:tblCellMar>")
              .Append("</w:tblPr><w:tblGrid><w:gridCol w:w=\"").Append(ancho).Append("\"/></w:tblGrid>")
              .Append("<w:tr><w:trPr><w:cantSplit/></w:trPr><w:tc><w:tcPr><w:tcW w:w=\"").Append(ancho).Append("\" w:type=\"dxa\"/></w:tcPr>");
        }

        private static string Sangria(int izquierda, int derecha, int primeraLinea, int colgante)
        {
            if (izquierda == 0 && derecha == 0 && primeraLinea == 0 && colgante == 0)
            {
                return string.Empty;
            }

            var sb = new StringBuilder("<w:ind");

            if (izquierda != 0)
            {
                sb.Append(" w:left=\"").Append(izquierda.ToString(Inv)).Append('"');
            }

            if (derecha != 0)
            {
                sb.Append(" w:right=\"").Append(derecha.ToString(Inv)).Append('"');
            }

            if (colgante != 0)
            {
                sb.Append(" w:hanging=\"").Append(colgante.ToString(Inv)).Append('"');
            }
            else if (primeraLinea != 0)
            {
                sb.Append(" w:firstLine=\"").Append(primeraLinea.ToString(Inv)).Append('"');
            }

            return sb.Append("/>").ToString();
        }

        /// <summary>Una forma flotante (rectangulo) de la memoria modelo, dentro de su run.</summary>
        private string Forma(long x, long y, long cx, long cy, string relleno, string? borde, long bordeEmu, bool detras, string ajuste)
        {
            var id = _dibujo++;
            var linea = borde is null
                ? "<a:ln><a:noFill/></a:ln>"
                : $"<a:ln w=\"{bordeEmu.ToString(Inv)}\"><a:solidFill><a:srgbClr val=\"{borde}\"/></a:solidFill></a:ln>";

            return "<w:r><w:rPr><w:noProof/></w:rPr><mc:AlternateContent><mc:Choice Requires=\"wps\"><w:drawing>" +
                   $"<wp:anchor distT=\"0\" distB=\"0\" distL=\"114300\" distR=\"114300\" simplePos=\"0\" relativeHeight=\"{(251650000 + id).ToString(Inv)}\" " +
                   $"behindDoc=\"{(detras ? 1 : 0)}\" locked=\"0\" layoutInCell=\"1\" allowOverlap=\"1\">" +
                   "<wp:simplePos x=\"0\" y=\"0\"/>" +
                   $"<wp:positionH relativeFrom=\"column\"><wp:posOffset>{x.ToString(Inv)}</wp:posOffset></wp:positionH>" +
                   $"<wp:positionV relativeFrom=\"paragraph\"><wp:posOffset>{y.ToString(Inv)}</wp:posOffset></wp:positionV>" +
                   $"<wp:extent cx=\"{cx.ToString(Inv)}\" cy=\"{cy.ToString(Inv)}\"/><wp:effectExtent l=\"0\" t=\"0\" r=\"0\" b=\"0\"/>{ajuste}" +
                   $"<wp:docPr id=\"{id.ToString(Inv)}\" name=\"Forma {id.ToString(Inv)}\"/><wp:cNvGraphicFramePr/>" +
                   "<a:graphic><a:graphicData uri=\"http://schemas.microsoft.com/office/word/2010/wordprocessingShape\"><wps:wsp><wps:cNvSpPr/>" +
                   $"<wps:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"{cx.ToString(Inv)}\" cy=\"{cy.ToString(Inv)}\"/></a:xfrm>" +
                   $"<a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom><a:solidFill><a:srgbClr val=\"{relleno}\"/></a:solidFill>{linea}</wps:spPr>" +
                   "<wps:bodyPr/></wps:wsp></a:graphicData></a:graphic></wp:anchor></w:drawing></mc:Choice></mc:AlternateContent></w:r>";
        }

        private string BarraRoja(Barra b) =>
            Forma(b.X, b.Y, DisenoMemoria.BarraAncho, DisenoMemoria.BarraAlto, DisenoMemoria.BarraColor, null, 0, true, "<wp:wrapNone/>");

        // La barra azul, sin pasar de lo alto de la hoja del cuerpo (en la carta de la empresa mide lo suyo, 7.30 in).
        private string BarraLateral() =>
            Forma(0, DisenoMemoria.LateralY, DisenoMemoria.LateralAncho,
                Math.Min(DisenoMemoria.LateralAlto, (long)((AltoDelCuerpoPt() - DisenoMemoria.Pt(DisenoMemoria.LateralY) - 4) * 12700)), DisenoMemoria.LateralRelleno,
                DisenoMemoria.LateralBorde, DisenoMemoria.LateralBordeEmu, false, "<wp:wrapSquare wrapText=\"bothSides\"/>");

        private static void Parrafo(StringBuilder sb, BloqueParrafo p, string? vineta, bool hojaNueva = false)
        {
            switch (p.Tipo)
            {
                case TipoParrafo.Subtitulo:
                    sb.Append("<w:p><w:pPr><w:keepNext/><w:spacing w:before=\"240\" w:after=\"120\"/></w:pPr>")
                      .Append(Run(p.Texto, negrita: true)).Append("</w:p>");
                    break;
                case TipoParrafo.SubtituloEnHojaNueva:
                    // El salto va en el mismo subtitulo (pageBreakBefore, en el orden del esquema: keepNext, pageBreakBefore, spacing),
                    // sin un parrafo vacio entre la tabla de antes y la hoja nueva; al principio de una hoja, sin salto.
                    sb.Append(hojaNueva ? "<w:p><w:pPr><w:keepNext/>" : "<w:p><w:pPr><w:keepNext/><w:pageBreakBefore/>")
                      .Append("<w:spacing w:before=\"240\" w:after=\"120\"/></w:pPr>").Append(Run(p.Texto, negrita: true)).Append("</w:p>");
                    break;
                case TipoParrafo.Vineta:
                    sb.Append("<w:p><w:pPr>")
                      .Append(vineta is null ? string.Empty : $"<w:pStyle w:val=\"{A(vineta)}\"/>")
                      .Append("<w:tabs><w:tab w:val=\"left\" w:pos=\"1134\"/></w:tabs>")
                      .Append("<w:spacing w:after=\"60\"/><w:ind w:left=\"1134\" w:hanging=\"360\"/></w:pPr>")
                      .Append(Run("•")).Append("<w:r><w:tab/></w:r>").Append(Run(p.Texto)).Append("</w:p>");
                    break;
                case TipoParrafo.Sangria:
                    sb.Append("<w:p><w:pPr><w:spacing w:after=\"60\"/><w:ind w:left=\"").Append(DisenoMemoria.SangriaIzquierda.ToString(Inv))
                      .Append("\" w:firstLine=\"1\"/></w:pPr>").Append(Run(p.Texto)).Append("</w:p>");
                    break;
                case TipoParrafo.Centrado:
                    sb.Append("<w:p><w:pPr><w:spacing w:after=\"120\"/><w:jc w:val=\"center\"/></w:pPr>")
                      .Append(Run(p.Texto)).Append("</w:p>");
                    break;
                case TipoParrafo.Derecha:
                    sb.Append("<w:p><w:pPr><w:jc w:val=\"right\"/></w:pPr>").Append(Run(p.Texto, negrita: true)).Append("</w:p>");
                    break;
                case TipoParrafo.Vacio:
                    sb.Append("<w:p/>");
                    break;
                case TipoParrafo.SaltoDePagina:
                    sb.Append("<w:p><w:r><w:br w:type=\"page\"/></w:r></w:p>");
                    break;
                default:
                    sb.Append("<w:p><w:pPr><w:spacing w:after=\"160\"/><w:ind w:left=\"").Append(DisenoMemoria.TextoIzquierda.ToString(Inv))
                      .Append("\"/></w:pPr>").Append(Run(p.Texto)).Append("</w:p>");
                    break;
            }
        }

        // ---- imagenes

        private void Imagen(StringBuilder sb, BloqueImagen im, string? estiloPie, double anchoUtilTwips)
        {
            var rid = RegistrarImagen(im.Ruta);

            if (rid is null)
            {
                return;
            }

            var datos = _partes["word/" + _imagenes.First(x => x.Id == rid).Destino];
            var (px, py) = MedidasImagen.Pixeles(datos);

            if (px <= 0 || py <= 0)
            {
                (px, py) = (576, 432);
            }

            // A lo mas el ancho de la pagina y el 75 % del alto, para que el pie quepa abajo. Con su ancho (las vistas del modelo, ronda
            // 25), a ese ancho aunque la imagen tenga mas pixeles.
            var maxX = anchoUtilTwips * 635.0;           // 1 twip = 635 EMU

            var anchoFijo = im.AnchoPt is > 0 and var a ? Math.Min(maxX, a * 12700.0) : 0;
            var maxY = AltoUtilTwips() * 635.0 * 0.75;

            // Ronda 26: las figuras del modelo (2.1.1 y 2.2.1), del alto en que caben dos con su pie en la hoja (DosPorHoja).
            if (DosPorHoja.EsDelModelo(im.Ruta))
            {
                maxY = Math.Min(maxY, DosPorHoja.AltoMaximoPt(im.Pie, AltoDelCuerpoPt(), anchoUtilTwips / 20.0) * 12700.0);
            }

            var cx = anchoFijo > 0 ? anchoFijo : px * 9525.0;   // 1 px a 96 ppp = 9525 EMU
            var cy = anchoFijo > 0 ? anchoFijo * py / px : py * 9525.0;
            var k = Math.Min(1, Math.Min(maxX / cx, maxY / cy));
            var ex = (long)(cx * k);
            var ey = (long)(cy * k);
            FiguraEnLinea(sb, rid, ex, ey, im.Numero, Path.GetFileName(im.Ruta));
            PieDeFigura(sb, im.Numero, im.Pie, estiloPie);
        }

        /// <summary>
        /// El diagrama de interaccion 3D de una hoja: el EMF de DiagramaEnLaMemoria (las mismas escenas y la
        /// misma disposicion que la vista previa), al tamaño que le toca en el ancho util, con su pie.
        /// </summary>
        private void Diagrama(StringBuilder sb, BloqueDiagrama dg, string? estiloPie, double anchoUtilTwips)
        {
            if (dg.Figura.Diagrama is null)
            {
                return;
            }

            var d = DiagramaEnLaMemoria.Disposicion(anchoUtilTwips / 20.0);
            var rid = RegistrarDatos(DiagramaEnLaMemoria.Emf(dg, d), "emf");
            FiguraEnLinea(sb, rid, (long)Math.Round(d.AnchoPt * 12700), (long)Math.Round(d.AltoPt * 12700), dg.Numero, $"diagrama {dg.Numero}.emf");
            PieDeFigura(sb, dg.Numero, dg.Pie, estiloPie);
        }

        /// <summary>Un croquis de la hoja (formas de Excel): un EMF centrado, a su tamaño o al ancho de la hoja, sin pie.</summary>
        private void Croquis(StringBuilder sb, BloqueCroquis cq, double anchoUtilTwips)
        {
            var k = CroquisEnLaMemoria.PtPorPx(cq, anchoUtilTwips / 20.0);
            var anchoPt = cq.Escena.Ancho * k;
            var emf = EmfDeEscena.Escribir(new[] { new EscenaEnLienzo(cq.Escena, 0, 0) }, cq.Escena.Ancho, cq.Escena.Alto, anchoPt, $"{cq.Hoja}: {cq.Nombre}");
            var rid = RegistrarDatos(emf, "emf");
            var dib = _dibujo++;
            var (ex, ey) = ((long)Math.Round(anchoPt * 12700), (long)Math.Round(cq.Escena.Alto * k * 12700));
            sb.Append("<w:p><w:pPr>").Append(cq.JuntoAlSiguiente ? "<w:keepNext/>" : string.Empty).Append("<w:spacing w:before=\"60\" w:after=\"60\"/><w:jc w:val=\"center\"/></w:pPr><w:r><w:drawing>")
              .Append("<wp:inline distT=\"0\" distB=\"0\" distL=\"0\" distR=\"0\">")
              .Append("<wp:extent cx=\"").Append(ex.ToString(Inv)).Append("\" cy=\"").Append(ey.ToString(Inv)).Append("\"/>")
              .Append("<wp:effectExtent l=\"0\" t=\"0\" r=\"0\" b=\"0\"/>")
              .Append("<wp:docPr id=\"").Append(dib.ToString(Inv)).Append("\" name=\"Croquis ").Append(dib.ToString(Inv)).Append("\" descr=\"").Append(A(cq.Hoja + ": " + cq.Nombre)).Append("\"/>")
              .Append("<wp:cNvGraphicFramePr><a:graphicFrameLocks noChangeAspect=\"1\"/></wp:cNvGraphicFramePr>")
              .Append("<a:graphic><a:graphicData uri=\"http://schemas.openxmlformats.org/drawingml/2006/picture\"><pic:pic>")
              .Append("<pic:nvPicPr><pic:cNvPr id=\"").Append(dib.ToString(Inv)).Append("\" name=\"croquis.emf\"/><pic:cNvPicPr/></pic:nvPicPr>")
              .Append("<pic:blipFill><a:blip r:embed=\"").Append(rid).Append("\"/><a:stretch><a:fillRect/></a:stretch></pic:blipFill>")
              .Append("<pic:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"").Append(ex.ToString(Inv)).Append("\" cy=\"").Append(ey.ToString(Inv)).Append("\"/></a:xfrm>")
              .Append("<a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></pic:spPr>")
              .Append("</pic:pic></a:graphicData></a:graphic></wp:inline></w:drawing></w:r></w:p>");
        }

        /// <summary>
        /// Un pedazo de hoja como imagen de CadLink (las capturas de «CAPTURAS DE HOJAS A WORD»): un EMF centrado, al ancho que
        /// le toca (Salida/HojaComoImagen.cs), sin pasar del ancho util ni del alto util (menos lo de su titulo), sin pie.
        /// </summary>
        private void PedazoComoImagen(StringBuilder sb, BloqueHojaComoImagen hi, double anchoUtilTwips)
        {
            if (hi.Tabla.Filas.Count == 0 || hi.Tabla.AnchosPt.Count == 0)
            {
                return;
            }

            var (anchoPt, altoPt) = HojaComoImagen.Tamano(hi.Tabla, hi.AnchoPt, anchoUtilTwips / 20.0, AltoUtilTwips() / 20.0 - 40);
            var emf = HojaComoImagen.Emf(hi.Tabla, anchoPt, $"{hi.Libro}: {hi.Tabla.Hoja} {hi.Tabla.Rango}");
            var rid = RegistrarDatos(emf, "emf");
            var dib = _dibujo++;
            var (ex, ey) = ((long)Math.Round(anchoPt * 12700), (long)Math.Round(altoPt * 12700));
            sb.Append("<w:p><w:pPr><w:spacing w:before=\"60\" w:after=\"60\"/><w:jc w:val=\"center\"/></w:pPr><w:r><w:drawing>")
              .Append("<wp:inline distT=\"0\" distB=\"0\" distL=\"0\" distR=\"0\">")
              .Append("<wp:extent cx=\"").Append(ex.ToString(Inv)).Append("\" cy=\"").Append(ey.ToString(Inv)).Append("\"/>")
              .Append("<wp:effectExtent l=\"0\" t=\"0\" r=\"0\" b=\"0\"/>")
              .Append("<wp:docPr id=\"").Append(dib.ToString(Inv)).Append("\" name=\"Hoja ").Append(dib.ToString(Inv)).Append("\" descr=\"").Append(A(hi.Tabla.Hoja)).Append("\"/>")
              .Append("<wp:cNvGraphicFramePr><a:graphicFrameLocks noChangeAspect=\"1\"/></wp:cNvGraphicFramePr>")
              .Append("<a:graphic><a:graphicData uri=\"http://schemas.openxmlformats.org/drawingml/2006/picture\"><pic:pic>")
              .Append("<pic:nvPicPr><pic:cNvPr id=\"").Append(dib.ToString(Inv)).Append("\" name=\"hoja.emf\"/><pic:cNvPicPr/></pic:nvPicPr>")
              .Append("<pic:blipFill><a:blip r:embed=\"").Append(rid).Append("\"/><a:stretch><a:fillRect/></a:stretch></pic:blipFill>")
              .Append("<pic:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"").Append(ex.ToString(Inv)).Append("\" cy=\"").Append(ey.ToString(Inv)).Append("\"/></a:xfrm>")
              .Append("<a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></pic:spPr>")
              .Append("</pic:pic></a:graphicData></a:graphic></wp:inline></w:drawing></w:r></w:p>");
        }

        /// <summary>Un dibujo de CadLink (el refuerzo del muro): un EMF con sus escenas, su pie y sus notas en letra chica.</summary>
        private void Dibujo(StringBuilder sb, BloqueDibujo db, string? estiloPie, double anchoUtilTwips)
        {
            // Ronda 28: una tabla de la memoria (la pone el armador enseguida, como BloqueTabla): aqui solo su pie, arriba y pegado a ella.
            if (db.Figura.Escenas.Count == 0)
            {
                if (db.Figura.Tabla is not null)
                {
                    PieDeFigura(sb, db.Numero, db.Pie, estiloPie, juntoAlSiguiente: true, despues: 60);
                }

                return;
            }

            var d = DibujosDeLaMemoria.Disposicion(db.Figura, anchoUtilTwips / 20.0);
            var rid = RegistrarDatos(DibujosDeLaMemoria.Emf(db, d), "emf");
            FiguraEnLinea(sb, rid, (long)Math.Round(d.AnchoPt * 12700), (long)Math.Round(d.AltoPt * 12700), db.Numero.Length > 0 ? db.Numero : "sin número " + _dibujo.ToString(Inv), $"dibujo {db.Numero}.emf",
                hojaNueva: db.Figura.HojaNueva && !_hojaNueva);
            // Ronda 28: la figura, su pie y sus notas juntos en la hoja (keepNext hasta la ultima nota).
            PieDeFigura(sb, db.Numero, db.Pie, estiloPie, juntoAlSiguiente: db.Figura.Notas.Count > 0);

            for (var i = 0; i < db.Figura.Notas.Count; i++)
            {
                sb.Append("<w:p><w:pPr>").Append(i < db.Figura.Notas.Count - 1 ? "<w:keepNext/>" : string.Empty).Append("<w:spacing w:before=\"0\" w:after=\"40\"/></w:pPr>")
                  .Append(Run(db.Figura.Notas[i], mediosPuntos: 16)).Append("</w:p>");
            }
        }

        /// <summary>El armado de la trabe de una hoja TRABE: el EMF de TrabeEnLaMemoria (las escenas de la vista previa), con su pie.</summary>
        private void Trabe(StringBuilder sb, BloqueDibujoDeTrabe dt, string? estiloPie, double anchoUtilTwips)
        {
            var (emf, ancho, alto) = TrabeEnLaMemoria.Emf(dt, anchoUtilTwips / 20.0);
            var rid = RegistrarDatos(emf, "emf");
            FiguraEnLinea(sb, rid, (long)Math.Round(ancho * 12700), (long)Math.Round(alto * 12700), dt.Numero, $"trabe {dt.Numero}.emf");
            PieDeFigura(sb, dt.Numero, dt.Pie, estiloPie);
        }

        /// <summary>El parrafo centrado de una figura con su dibujo en linea (se queda con su pie: keepNext). «ex», «ey»: EMU.</summary>
        private void FiguraEnLinea(StringBuilder sb, string rid, long ex, long ey, string numero, string archivo, bool hojaNueva = false)
        {
            var dib = _dibujo++;

            sb.Append("<w:p><w:pPr><w:keepNext/>").Append(hojaNueva ? "<w:pageBreakBefore/>" : string.Empty).Append("<w:spacing w:before=\"240\" w:after=\"60\"/><w:jc w:val=\"center\"/></w:pPr><w:r><w:drawing>")
              .Append("<wp:inline distT=\"0\" distB=\"0\" distL=\"0\" distR=\"0\">")
              .Append("<wp:extent cx=\"").Append(ex.ToString(Inv)).Append("\" cy=\"").Append(ey.ToString(Inv)).Append("\"/>")
              .Append("<wp:effectExtent l=\"0\" t=\"0\" r=\"0\" b=\"0\"/>")
              .Append("<wp:docPr id=\"").Append(dib.ToString(Inv)).Append("\" name=\"Figura ").Append(A(numero)).Append("\"/>")
              .Append("<wp:cNvGraphicFramePr><a:graphicFrameLocks noChangeAspect=\"1\"/></wp:cNvGraphicFramePr>")
              .Append("<a:graphic><a:graphicData uri=\"http://schemas.openxmlformats.org/drawingml/2006/picture\"><pic:pic>")
              .Append("<pic:nvPicPr><pic:cNvPr id=\"").Append(dib.ToString(Inv)).Append("\" name=\"").Append(A(archivo)).Append("\"/><pic:cNvPicPr/></pic:nvPicPr>")
              .Append("<pic:blipFill><a:blip r:embed=\"").Append(rid).Append("\"/><a:stretch><a:fillRect/></a:stretch></pic:blipFill>")
              .Append("<pic:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"").Append(ex.ToString(Inv)).Append("\" cy=\"").Append(ey.ToString(Inv)).Append("\"/></a:xfrm>")
              .Append("<a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></pic:spPr>")
              .Append("</pic:pic></a:graphicData></a:graphic></wp:inline></w:drawing></w:r></w:p>");
        }

        /// <summary>
        /// El pie: «Fig. 2.» + el campo SEQ Fig, que reinicia en cada Titulo 1. El indice de figuras
        /// (TOC \c "Fig") junta los parrafos que traen ese campo.
        /// </summary>
        private static void PieDeFigura(StringBuilder sb, string numero, string pie, string? estiloPie, bool juntoAlSiguiente = false, int despues = 240)
        {
            // Ronda 28: sin numero (los tableros de las losas): el pie sin «Fig.» ni campo SEQ, asi que no entra al indice de figuras.
            if (numero.Length == 0)
            {
                sb.Append("<w:p><w:pPr>").Append(estiloPie is null ? string.Empty : $"<w:pStyle w:val=\"{A(estiloPie)}\"/>").Append(juntoAlSiguiente ? "<w:keepNext/>" : string.Empty)
                  .Append("<w:spacing w:after=\"").Append(despues.ToString(Inv)).Append("\"/><w:jc w:val=\"center\"/></w:pPr>").Append(Run(pie, cursiva: estiloPie is null)).Append("</w:p>");
                return;
            }

            var partes = numero.Split('.');
            var cap = partes.Length > 1 ? string.Join(".", partes[..^1]) : "1";
            var n = partes[^1];

            sb.Append("<w:p><w:pPr>").Append(estiloPie is null ? string.Empty : $"<w:pStyle w:val=\"{A(estiloPie)}\"/>").Append(juntoAlSiguiente ? "<w:keepNext/>" : string.Empty)
              .Append("<w:spacing w:after=\"").Append(despues.ToString(Inv)).Append("\"/><w:jc w:val=\"center\"/></w:pPr>")
              .Append(Run($"Fig. {cap}.", cursiva: estiloPie is null))
              .Append("<w:fldSimple w:instr=\" SEQ Fig \\* ARABIC \\s 1 \">").Append(Run(n, cursiva: estiloPie is null)).Append("</w:fldSimple>")
              .Append(Run(" " + pie, cursiva: estiloPie is null)).Append("</w:p>");
        }

        // ---- tablas de Excel

        /// <summary>
        /// La tabla de un pedazo de hoja. Devuelve si escribio algo. El parrafo que la separa de lo que sigue no va aqui (ronda 25): lo
        /// pone Cuerpo segun lo que sigue (SepararDeLaTabla).
        /// </summary>
        private static bool Tabla(StringBuilder sb, TablaMemoria t, double anchoUtilTwips)
        {
            if (t.Filas.Count == 0 || t.AnchosPt.Count == 0)
            {
                return false;
            }

            var k = EscalaTabla.Factor(t, anchoUtilTwips / 20.0);
            var anchos = t.AnchosPt.Select(a => Math.Max(1, (int)Math.Round(a * k * 20))).ToList();
            var total = anchos.Sum();

            sb.Append("<w:tbl><w:tblPr><w:tblW w:w=\"").Append(total.ToString(Inv)).Append("\" w:type=\"dxa\"/>")
              .Append("<w:jc w:val=\"center\"/>")
              .Append("<w:tblLayout w:type=\"fixed\"/>")
              .Append("<w:tblCellMar><w:top w:w=\"0\" w:type=\"dxa\"/><w:left w:w=\"28\" w:type=\"dxa\"/>")
              .Append("<w:bottom w:w=\"0\" w:type=\"dxa\"/><w:right w:w=\"28\" w:type=\"dxa\"/></w:tblCellMar>")
              .Append("<w:tblLook w:val=\"0000\" w:firstRow=\"0\" w:lastRow=\"0\" w:firstColumn=\"0\" w:lastColumn=\"0\" w:noHBand=\"1\" w:noVBand=\"1\"/>")
              .Append("</w:tblPr><w:tblGrid>");

            foreach (var a in anchos)
            {
                sb.Append("<w:gridCol w:w=\"").Append(a.ToString(Inv)).Append("\"/>");
            }

            sb.Append("</w:tblGrid>");

            var ocupacion = t.Ocupacion();

            for (var f = 0; f < t.Filas.Count; f++)
            {
                var fila = t.Filas[f];
                var alto = Math.Max(1, (int)Math.Round(fila.AltoPt * k * 20));
                sb.Append("<w:tr><w:trPr><w:cantSplit/><w:trHeight w:val=\"").Append(alto.ToString(Inv)).Append("\" w:hRule=\"atLeast\"/></w:trPr>");

                var c = 0;

                while (c < anchos.Count)
                {
                    var o = ocupacion[f, c];

                    if (o is null)
                    {
                        // No deberia pasar (cada posicion la ocupa alguien), pero una celda vacia
                        // deja la tabla bien formada.
                        sb.Append("<w:tc><w:tcPr><w:tcW w:w=\"").Append(anchos[c].ToString(Inv)).Append("\" w:type=\"dxa\"/></w:tcPr><w:p/></w:tc>");
                        c++;
                        continue;
                    }

                    var (celda, f0, c0) = o.Value;
                    var span = Math.Min(celda.ColSpan, anchos.Count - c0);
                    var ancho = anchos.Skip(c0).Take(span).Sum();
                    var continuacion = f0 != f;

                    // En una combinada vertical, el borde de arriba es el del primer renglon y
                    // el de abajo el del ultimo; los de en medio no se dibujan.
                    var ultimaFila = f == Math.Min(f0 + celda.RowSpan, t.Filas.Count) - 1;

                    Celda(sb, celda, ancho, span, celda.RowSpan > 1 ? (continuacion ? "continue" : "restart") : null,
                        continuacion, ultimaFila, k);
                    c = c0 + span;
                }

                sb.Append("</w:tr>");
            }

            sb.Append("</w:tbl>");
            return true;
        }

        private static void Celda(StringBuilder sb, CeldaTabla c, int ancho, int span, string? vMerge, bool continuacion,
            bool ultimaFila, double k)
        {
            var e = c.Estilo;
            sb.Append("<w:tc><w:tcPr><w:tcW w:w=\"").Append(ancho.ToString(Inv)).Append("\" w:type=\"dxa\"/>");

            if (span > 1)
            {
                sb.Append("<w:gridSpan w:val=\"").Append(span.ToString(Inv)).Append("\"/>");
            }

            if (vMerge == "restart")
            {
                sb.Append("<w:vMerge w:val=\"restart\"/>");
            }
            else if (vMerge == "continue")
            {
                sb.Append("<w:vMerge/>");
            }

            var bordes = new StringBuilder();
            Borde(bordes, "top", continuacion ? default : e.Arriba);
            Borde(bordes, "left", e.Izquierdo);
            Borde(bordes, "bottom", ultimaFila ? c.Abajo : default);
            Borde(bordes, "right", c.Derecho);

            if (bordes.Length > 0)
            {
                sb.Append("<w:tcBorders>").Append(bordes).Append("</w:tcBorders>");
            }

            if (e.Relleno is { } r)
            {
                sb.Append("<w:shd w:val=\"clear\" w:color=\"auto\" w:fill=\"").Append(r).Append("\"/>");
            }

            sb.Append("<w:vAlign w:val=\"").Append(e.VerticalCelda switch { "top" => "top", "center" => "center", _ => "bottom" }).Append("\"/>");
            sb.Append("</w:tcPr>");

            var tam = (int)Math.Round(EscalaTabla.Letra(e.TamanoPt, k) * 2);
            var marcaParrafo = $"<w:rPr><w:sz w:val=\"{tam.ToString(Inv)}\"/><w:szCs w:val=\"{tam.ToString(Inv)}\"/></w:rPr>";
            var jc = c.Alineacion switch { "center" => "center", "right" => "right", "justify" => "both", _ => "left" };

            sb.Append("<w:p><w:pPr><w:spacing w:before=\"0\" w:after=\"0\" w:line=\"240\" w:lineRule=\"auto\"/>");

            if (e.Sangria > 0)
            {
                sb.Append("<w:ind w:left=\"").Append(((int)Math.Round(e.Sangria * 7 * 15 * k)).ToString(Inv)).Append("\"/>");
            }

            sb.Append("<w:jc w:val=\"").Append(jc).Append("\"/>").Append(marcaParrafo).Append("</w:pPr>");

            if (!continuacion && c.Texto.Length > 0)
            {
                var color = c.ColorFormato ?? e.ColorTexto;
                var lineas = c.Texto.Replace("\r\n", "\n").Split('\n');

                for (var i = 0; i < lineas.Length; i++)
                {
                    sb.Append("<w:r>");
                    RunPr(sb, e.Fuente, e.Negrita, e.Cursiva, e.Tachado, color, tam, e.Subrayado, e.Vertical);

                    if (i > 0)
                    {
                        sb.Append("<w:br/>");
                    }

                    sb.Append("<w:t xml:space=\"preserve\">").Append(T(lineas[i])).Append("</w:t></w:r>");
                }
            }

            sb.Append("</w:p></w:tc>");
        }

        private static void Borde(StringBuilder sb, string lado, BordeExcel b)
        {
            if (!b.Hay)
            {
                return;
            }

            var (val, sz) = b.Estilo switch
            {
                "hair" => ("single", 2),
                "thin" => ("single", 4),
                "medium" => ("single", 8),
                "thick" => ("single", 12),
                "double" => ("double", 4),
                "dotted" => ("dotted", 4),
                "dashed" => ("dashed", 4),
                "mediumDashed" => ("dashed", 8),
                "dashDot" => ("dotDash", 4),
                "mediumDashDot" => ("dotDash", 8),
                "dashDotDot" => ("dotDotDash", 4),
                "mediumDashDotDot" => ("dotDotDash", 8),
                "slantDashDot" => ("dashDotStroked", 8),
                _ => ("single", 4),
            };

            sb.Append("<w:").Append(lado).Append(" w:val=\"").Append(val).Append("\" w:sz=\"").Append(sz.ToString(Inv))
              .Append("\" w:space=\"0\" w:color=\"").Append(b.Color).Append("\"/>");
        }

        private static void RunPr(StringBuilder sb, string fuente, bool negrita, bool cursiva, bool tachado, string color, int mediosPuntos,
            bool subrayado, string vertical)
        {
            sb.Append("<w:rPr>");
            var f = A(fuente);
            sb.Append("<w:rFonts w:ascii=\"").Append(f).Append("\" w:hAnsi=\"").Append(f).Append("\" w:cs=\"").Append(f).Append("\"/>");

            if (negrita)
            {
                sb.Append("<w:b/><w:bCs/>");
            }

            if (cursiva)
            {
                sb.Append("<w:i/><w:iCs/>");
            }

            if (tachado)
            {
                sb.Append("<w:strike/>");
            }

            if (color != "000000")
            {
                sb.Append("<w:color w:val=\"").Append(color).Append("\"/>");
            }

            sb.Append("<w:sz w:val=\"").Append(mediosPuntos.ToString(Inv)).Append("\"/><w:szCs w:val=\"").Append(mediosPuntos.ToString(Inv)).Append("\"/>");

            if (subrayado)
            {
                sb.Append("<w:u w:val=\"single\"/>");
            }

            if (vertical is "superscript" or "subscript")
            {
                sb.Append("<w:vertAlign w:val=\"").Append(vertical).Append("\"/>");
            }

            sb.Append("</w:rPr>");
        }

        /// <summary>Un run de texto con el formato basico que hace falta fuera de las tablas.</summary>
        private static string Run(string texto, bool negrita = false, int mediosPuntos = 0, bool cursiva = false, string? color = null)
        {
            var sb = new StringBuilder("<w:r>");

            if (negrita || mediosPuntos > 0 || cursiva || color is not null)
            {
                sb.Append("<w:rPr>");

                if (negrita)
                {
                    sb.Append("<w:b/><w:bCs/>");
                }

                if (cursiva)
                {
                    sb.Append("<w:i/><w:iCs/>");
                }

                if (color is not null)
                {
                    sb.Append("<w:color w:val=\"").Append(color).Append("\"/>");
                }

                if (mediosPuntos > 0)
                {
                    sb.Append("<w:sz w:val=\"").Append(mediosPuntos.ToString(Inv)).Append("\"/><w:szCs w:val=\"").Append(mediosPuntos.ToString(Inv)).Append("\"/>");
                }

                sb.Append("</w:rPr>");
            }

            sb.Append("<w:t xml:space=\"preserve\">").Append(T(texto)).Append("</w:t></w:r>");
            return sb.ToString();
        }

        // ---------------------------------------------------------------- empaquetar

        private byte[] Empaquetar(byte[] documento, MemoriaArmada doc)
        {
            XNamespace pr = Rels;

            // 1) Relaciones del documento: las de la plantilla que no apuntan al contenido viejo,
            //    mas las imagenes nuevas.
            var relsDoc = new XElement(pr + "Relationships");

            if (_partes.TryGetValue("word/_rels/document.xml.rels", out var viejas))
            {
                foreach (var rel in Xml(viejas).Root!.Elements(pr + "Relationship"))
                {
                    var tipo = (string?)rel.Attribute("Type") ?? string.Empty;

                    if (RelacionesQueSeQuedan.Any(t => tipo.EndsWith(t, StringComparison.Ordinal)))
                    {
                        relsDoc.Add(new XElement(rel));
                    }
                }
            }

            foreach (var (id, destino) in _imagenes)
            {
                relsDoc.Add(new XElement(pr + "Relationship",
                    new XAttribute("Id", id), new XAttribute("Type", TipoImagen), new XAttribute("Target", destino)));
            }

            _partes["word/document.xml"] = documento;
            _partes["word/_rels/document.xml.rels"] = Bytes(new XDocument(new XDeclaration("1.0", "UTF-8", "yes"), relsDoc));

            // 2) La miniatura del modelo ya no corresponde: fuera de las relaciones del paquete.
            if (_partes.TryGetValue("_rels/.rels", out var relsPaquete))
            {
                var d = Xml(relsPaquete);
                d.Root!.Elements(pr + "Relationship")
                    .Where(r => ((string?)r.Attribute("Type") ?? string.Empty).EndsWith("/thumbnail", StringComparison.Ordinal))
                    .Remove();
                _partes["_rels/.rels"] = Bytes(d);
            }

            // 3) Lo que ya nadie referencia (las fotos y graficas del contenido viejo) se quita.
            QuitarHuerfanos();

            // 4) Que los campos (indice, REF NOM) se actualicen al abrir.
            ActualizarCamposAlAbrir();

            // 5) Que Word no comprima las imagenes (a 220 ppp) al guardar ni al hacer el PDF.
            NoComprimirImagenes();
            Propiedades(doc);
            TiposDeContenido();

            using var ms = new MemoryStream();

            using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
            {
                void Poner(string nombre, byte[] datos)
                {
                    var e = zip.CreateEntry(nombre, CompressionLevel.Optimal);
                    using var s = e.Open();
                    s.Write(datos, 0, datos.Length);
                }

                Poner("[Content_Types].xml", _partes["[Content_Types].xml"]);

                foreach (var (nombre, datos) in _partes.OrderBy(p => p.Key, StringComparer.Ordinal))
                {
                    if (nombre != "[Content_Types].xml")
                    {
                        Poner(nombre, datos);
                    }
                }
            }

            return ms.ToArray();
        }

        private static byte[] Bytes(XDocument d)
        {
            using var ms = new MemoryStream();
            using (var xw = System.Xml.XmlWriter.Create(ms, new System.Xml.XmlWriterSettings { Encoding = new UTF8Encoding(false) }))
            {
                d.Save(xw);
            }

            return ms.ToArray();
        }

        /// <summary>La parte a la que apunta una relacion, en ruta del paquete.</summary>
        private static string Resolver(string origen, string destino)
        {
            if (destino.StartsWith("/", StringComparison.Ordinal))
            {
                return destino.TrimStart('/');
            }

            var carpeta = origen.Contains('/') ? origen[..origen.LastIndexOf('/')] : string.Empty;
            var partes = (carpeta.Length > 0 ? carpeta + "/" + destino : destino).Split('/').ToList();
            var pila = new List<string>();

            foreach (var p in partes)
            {
                if (p == "..")
                {
                    if (pila.Count > 0)
                    {
                        pila.RemoveAt(pila.Count - 1);
                    }
                }
                else if (p != "." && p.Length > 0)
                {
                    pila.Add(p);
                }
            }

            return string.Join("/", pila);
        }

        private static string RelsDe(string parte)
        {
            var i = parte.LastIndexOf('/');
            return i < 0 ? $"_rels/{parte}.rels" : $"{parte[..i]}/_rels/{parte[(i + 1)..]}.rels";
        }

        private void QuitarHuerfanos()
        {
            XNamespace pr = Rels;
            var vivas = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "[Content_Types].xml", "_rels/.rels" };
            var pendientes = new Queue<string>();
            pendientes.Enqueue(string.Empty);

            while (pendientes.Count > 0)
            {
                var parte = pendientes.Dequeue();
                var rels = parte.Length == 0 ? "_rels/.rels" : RelsDe(parte);

                if (!_partes.TryGetValue(rels, out var b))
                {
                    continue;
                }

                vivas.Add(rels);

                foreach (var rel in Xml(b).Root!.Elements(pr + "Relationship"))
                {
                    if ((string?)rel.Attribute("TargetMode") == "External")
                    {
                        continue;
                    }

                    var destino = (string?)rel.Attribute("Target");

                    if (destino is null)
                    {
                        continue;
                    }

                    var p = Resolver(parte, destino);

                    if (vivas.Add(p))
                    {
                        pendientes.Enqueue(p);
                    }
                }
            }

            foreach (var nombre in _partes.Keys.ToList())
            {
                if (!vivas.Contains(nombre))
                {
                    _partes.Remove(nombre);
                }
            }
        }

        private void ActualizarCamposAlAbrir()
        {
            if (!_partes.TryGetValue("word/settings.xml", out var b))
            {
                return;
            }

            XNamespace w = W;
            var d = Xml(b);
            var raiz = d.Root!;
            var ya = raiz.Element(w + "updateFields");

            if (ya is not null)
            {
                ya.SetAttributeValue(w + "val", "true");
            }
            else
            {
                // updateFields va ANTES de estos en CT_Settings. Se mete delante del primero que
                // haya; si no hay ninguno, al final.
                var despues = new[]
                {
                    "hdrShapeDefaults", "footnotePr", "endnotePr", "compat", "docVars", "rsids", "mathPr", "attachedSchema",
                    "themeFontLang", "clrSchemeMapping", "doNotIncludeSubdocsInStats", "doNotAutoCompressPictures", "forceUpgrade",
                    "captions", "readModeInkLockDown", "smartTagType", "schemaLibrary", "shapeDefaults", "doNotEmbedSmartTags",
                    "decimalSymbol", "listSeparator",
                };

                var nuevo = new XElement(w + "updateFields", new XAttribute(w + "val", "true"));
                var ancla = raiz.Elements().FirstOrDefault(e => despues.Contains(e.Name.LocalName));

                if (ancla is not null)
                {
                    ancla.AddBeforeSelf(nuevo);
                }
                else
                {
                    raiz.Add(nuevo);
                }
            }

            _partes["word/settings.xml"] = Bytes(d);
        }

        /// <summary>
        /// «No comprimir las imagenes del archivo» (Archivo › Opciones › Avanzadas › Tamaño y calidad de imagen; es lo
        /// mismo que «Alta fidelidad»): sin esto Word baja las imagenes a su resolucion predeterminada (220 ppp) al
        /// guardar el documento y al exportarlo a PDF, y el PNG de un calculo a 400 ppp se ve borroso otra vez.
        /// w:doNotAutoCompressPictures va en CT_Settings despues de doNotIncludeSubdocsInStats y antes de
        /// forceUpgrade (y de lo que sigue); los w14/w15 del final van despues de todos.
        /// </summary>
        private void NoComprimirImagenes()
        {
            if (!_partes.TryGetValue("word/settings.xml", out var b))
            {
                return;
            }

            XNamespace w = W;
            var d = Xml(b);
            var raiz = d.Root!;

            if (raiz.Element(w + "doNotAutoCompressPictures") is not null)
            {
                return;
            }

            var despues = new[]
            {
                "forceUpgrade", "captions", "readModeInkLockDown", "smartTagType", "schemaLibrary", "shapeDefaults",
                "doNotEmbedSmartTags", "decimalSymbol", "listSeparator",
            };

            var nuevo = new XElement(w + "doNotAutoCompressPictures");
            // De otro espacio de nombres solo m:mathPr va antes; sl:schemaLibrary y los w14, w15... van despues.
            var ancla = raiz.Elements().FirstOrDefault(e => e.Name.Namespace == w
                ? despues.Contains(e.Name.LocalName)
                : e.Name.LocalName != "mathPr");

            if (ancla is not null)
            {
                ancla.AddBeforeSelf(nuevo);
            }
            else
            {
                raiz.Add(nuevo);
            }

            _partes["word/settings.xml"] = Bytes(d);
        }

        private void Propiedades(MemoriaArmada doc)
        {
            XNamespace dc = "http://purl.org/dc/elements/1.1/";
            XNamespace dcterms = "http://purl.org/dc/terms/";
            XNamespace cp = "http://schemas.openxmlformats.org/package/2006/metadata/core-properties";
            XNamespace xsi = "http://www.w3.org/2001/XMLSchema-instance";

            var ahora = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", Inv);
            var titulo = "Memoria de cálculo" + (string.IsNullOrWhiteSpace(doc.Datos.Proyecto) ? string.Empty : " - " + doc.Datos.Proyecto);

            var core = new XDocument(new XDeclaration("1.0", "UTF-8", "yes"),
                new XElement(cp + "coreProperties",
                    new XAttribute(XNamespace.Xmlns + "cp", cp.NamespaceName),
                    new XAttribute(XNamespace.Xmlns + "dc", dc.NamespaceName),
                    new XAttribute(XNamespace.Xmlns + "dcterms", dcterms.NamespaceName),
                    new XAttribute(XNamespace.Xmlns + "xsi", xsi.NamespaceName),
                    new XElement(dc + "title", titulo),
                    new XElement(dc + "creator", string.IsNullOrWhiteSpace(doc.Datos.Calculo) ? "CadLink" : doc.Datos.Calculo),
                    new XElement(cp + "lastModifiedBy", "CadLink"),
                    new XElement(dcterms + "created", new XAttribute(xsi + "type", "dcterms:W3CDTF"), ahora),
                    new XElement(dcterms + "modified", new XAttribute(xsi + "type", "dcterms:W3CDTF"), ahora)));

            _partes["docProps/core.xml"] = Bytes(core);

            // Si la plantilla no traia las propiedades, se enlazan.
            XNamespace pr = Rels;

            if (_partes.TryGetValue("_rels/.rels", out var b))
            {
                var d = Xml(b);

                if (!d.Root!.Elements(pr + "Relationship").Any(r => ((string?)r.Attribute("Type") ?? string.Empty).EndsWith("/core-properties", StringComparison.Ordinal)))
                {
                    d.Root.Add(new XElement(pr + "Relationship",
                        new XAttribute("Id", "rIdCore"),
                        new XAttribute("Type", "http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties"),
                        new XAttribute("Target", "docProps/core.xml")));
                    _partes["_rels/.rels"] = Bytes(d);
                }
            }
        }

        private void TiposDeContenido()
        {
            XNamespace ct = "http://schemas.openxmlformats.org/package/2006/content-types";
            XDocument d;

            if (_partes.TryGetValue("[Content_Types].xml", out var b))
            {
                d = Xml(b);
            }
            else
            {
                d = new XDocument(new XElement(ct + "Types"));
            }

            var raiz = d.Root!;

            // Los Override de partes que ya no estan se quitan: Word se queja si sobran.
            raiz.Elements(ct + "Override")
                .Where(o => !_partes.ContainsKey(((string?)o.Attribute("PartName") ?? string.Empty).TrimStart('/')))
                .Remove();

            var porExtension = new Dictionary<string, string>
            {
                ["rels"] = "application/vnd.openxmlformats-package.relationships+xml",
                ["xml"] = "application/xml",
                ["png"] = "image/png",
                ["jpg"] = "image/jpeg",
                ["jpeg"] = "image/jpeg",
                ["gif"] = "image/gif",
                ["bmp"] = "image/bmp",
                ["tif"] = "image/tiff",
                ["tiff"] = "image/tiff",
                ["emf"] = "image/x-emf",
                ["wmf"] = "image/x-wmf",
                ["svg"] = "image/svg+xml",
            };

            var usadas = _partes.Keys.Select(k => Path.GetExtension(k).TrimStart('.').ToLowerInvariant()).ToHashSet();

            foreach (var (ext, tipo) in porExtension)
            {
                if (!usadas.Contains(ext))
                {
                    continue;
                }

                if (!raiz.Elements(ct + "Default").Any(x => string.Equals((string?)x.Attribute("Extension"), ext, StringComparison.OrdinalIgnoreCase)))
                {
                    raiz.AddFirst(new XElement(ct + "Default", new XAttribute("Extension", ext), new XAttribute("ContentType", tipo)));
                }
            }

            void Asegurar(string parte, string tipo)
            {
                if (!_partes.ContainsKey(parte))
                {
                    return;
                }

                if (!raiz.Elements(ct + "Override").Any(o => string.Equals(((string?)o.Attribute("PartName"))?.TrimStart('/'), parte, StringComparison.OrdinalIgnoreCase)))
                {
                    raiz.Add(new XElement(ct + "Override", new XAttribute("PartName", "/" + parte), new XAttribute("ContentType", tipo)));
                }
            }

            Asegurar("word/document.xml", "application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml");
            Asegurar("word/styles.xml", "application/vnd.openxmlformats-officedocument.wordprocessingml.styles+xml");
            Asegurar("word/settings.xml", "application/vnd.openxmlformats-officedocument.wordprocessingml.settings+xml");
            Asegurar("docProps/core.xml", "application/vnd.openxmlformats-package.core-properties+xml");

            // Las Default deben ir antes de las Override (asi lo pide el esquema).
            var defaults = raiz.Elements(ct + "Default").ToList();
            var overrides = raiz.Elements(ct + "Override").ToList();
            raiz.RemoveNodes();
            raiz.Add(defaults);
            raiz.Add(overrides);

            _partes["[Content_Types].xml"] = Bytes(d);
        }
    }

    // ======================================================================
    //  UTILIDADES
    // ======================================================================

    /// <summary>Texto para un nodo XML: escapado y sin caracteres de control que el XML no admite.</summary>
    private static string T(string s)
    {
        if (string.IsNullOrEmpty(s))
        {
            return string.Empty;
        }

        var sb = new StringBuilder(s.Length + 16);

        foreach (var c in s)
        {
            switch (c)
            {
                case '&':
                    sb.Append("&amp;");
                    break;
                case '<':
                    sb.Append("&lt;");
                    break;
                case '>':
                    sb.Append("&gt;");
                    break;
                case '\t':
                    sb.Append(' ');
                    break;
                default:
                    // El XML no admite caracteres de control (Excel a veces los guarda) ni
                    // U+FFFE/U+FFFF.
                    if ((c >= 0x20 && c < 0xFFFE) || c == '\n' || c == '\r')
                    {
                        sb.Append(c);
                    }

                    break;
            }
        }

        return sb.ToString();
    }

    /// <summary>Texto para un atributo XML.</summary>
    private static string A(string s) => T(s).Replace("\"", "&quot;");

    /// <summary>Una plantilla minima, por si no hay la de la empresa: estilos basicos y una sola seccion.</summary>
    private static Dictionary<string, byte[]> PlantillaBasica()
    {
        var u = new UTF8Encoding(false);
        var p = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["[Content_Types].xml"] = u.GetBytes(
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
                "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                "<Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/>" +
                "<Override PartName=\"/word/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.styles+xml\"/>" +
                "<Override PartName=\"/word/settings.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.settings+xml\"/>" +
                "</Types>"),
            ["_rels/.rels"] = u.GetBytes(
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                $"<Relationships xmlns=\"{Rels}\">" +
                "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/>" +
                "</Relationships>"),
            ["word/_rels/document.xml.rels"] = u.GetBytes(
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                $"<Relationships xmlns=\"{Rels}\">" +
                "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>" +
                "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/settings\" Target=\"settings.xml\"/>" +
                "</Relationships>"),
            ["word/settings.xml"] = u.GetBytes(
                $"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><w:settings xmlns:w=\"{W}\"><w:defaultTabStop w:val=\"708\"/><w:compat/></w:settings>"),
            ["word/document.xml"] = u.GetBytes(
                $"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><w:document xmlns:w=\"{W}\"><w:body><w:sectPr>" +
                "<w:pgSz w:w=\"12240\" w:h=\"15840\"/><w:pgMar w:top=\"1440\" w:right=\"1077\" w:bottom=\"1440\" w:left=\"1077\" w:header=\"567\" w:footer=\"851\" w:gutter=\"0\"/>" +
                "<w:pgNumType w:start=\"1\"/><w:cols w:space=\"708\"/></w:sectPr></w:body></w:document>"),
            ["word/styles.xml"] = u.GetBytes(EstilosBasicos),
        };

        return p;
    }

    private const string EstilosBasicos =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
        "<w:styles xmlns:w=\"" + W + "\">" +
        "<w:docDefaults><w:rPrDefault><w:rPr><w:rFonts w:ascii=\"Arial\" w:hAnsi=\"Arial\" w:cs=\"Arial\"/><w:sz w:val=\"24\"/><w:szCs w:val=\"24\"/><w:lang w:val=\"es-MX\"/></w:rPr></w:rPrDefault>" +
        "<w:pPrDefault><w:pPr><w:spacing w:after=\"0\" w:line=\"240\" w:lineRule=\"auto\"/></w:pPr></w:pPrDefault></w:docDefaults>" +
        "<w:style w:type=\"paragraph\" w:default=\"1\" w:styleId=\"Normal\"><w:name w:val=\"Normal\"/><w:qFormat/><w:pPr><w:jc w:val=\"both\"/></w:pPr></w:style>" +
        "<w:style w:type=\"paragraph\" w:styleId=\"Ttulo1\"><w:name w:val=\"heading 1\"/><w:basedOn w:val=\"Normal\"/><w:next w:val=\"Normal\"/><w:qFormat/><w:pPr><w:keepNext/><w:keepLines/><w:spacing w:before=\"240\" w:after=\"120\"/><w:jc w:val=\"left\"/><w:outlineLvl w:val=\"0\"/></w:pPr><w:rPr><w:b/><w:caps/><w:color w:val=\"002060\"/><w:sz w:val=\"44\"/></w:rPr></w:style>" +
        "<w:style w:type=\"paragraph\" w:styleId=\"Ttulo2\"><w:name w:val=\"heading 2\"/><w:basedOn w:val=\"Normal\"/><w:next w:val=\"Normal\"/><w:qFormat/><w:pPr><w:keepNext/><w:keepLines/><w:spacing w:before=\"240\" w:after=\"120\"/><w:jc w:val=\"left\"/><w:outlineLvl w:val=\"1\"/></w:pPr><w:rPr><w:b/><w:caps/><w:color w:val=\"002060\"/><w:sz w:val=\"36\"/></w:rPr></w:style>" +
        "<w:style w:type=\"paragraph\" w:styleId=\"Ttulo3\"><w:name w:val=\"heading 3\"/><w:basedOn w:val=\"Normal\"/><w:next w:val=\"Normal\"/><w:qFormat/><w:pPr><w:keepNext/><w:keepLines/><w:spacing w:before=\"240\" w:after=\"60\"/><w:jc w:val=\"left\"/><w:outlineLvl w:val=\"2\"/></w:pPr><w:rPr><w:b/><w:color w:val=\"1F3763\"/><w:sz w:val=\"28\"/></w:rPr></w:style>" +
        "<w:style w:type=\"paragraph\" w:styleId=\"Ttulo\"><w:name w:val=\"Title\"/><w:basedOn w:val=\"Normal\"/><w:qFormat/><w:pPr><w:jc w:val=\"center\"/></w:pPr><w:rPr><w:i/></w:rPr></w:style>" +
        "<w:style w:type=\"paragraph\" w:customStyle=\"1\" w:styleId=\"INFO\"><w:name w:val=\"INFO\"/><w:basedOn w:val=\"Normal\"/><w:pPr><w:spacing w:before=\"120\" w:after=\"120\" w:line=\"360\" w:lineRule=\"auto\"/><w:ind w:left=\"1354\" w:right=\"1354\"/><w:jc w:val=\"center\"/></w:pPr><w:rPr><w:b/></w:rPr></w:style>" +
        "<w:style w:type=\"paragraph\" w:styleId=\"TtuloTDC\"><w:name w:val=\"TOC Heading\"/><w:basedOn w:val=\"Normal\"/><w:next w:val=\"Normal\"/><w:pPr><w:spacing w:after=\"240\"/><w:jc w:val=\"left\"/></w:pPr><w:rPr><w:color w:val=\"2F5496\"/><w:sz w:val=\"32\"/></w:rPr></w:style>" +
        "<w:style w:type=\"paragraph\" w:styleId=\"TDC1\"><w:name w:val=\"toc 1\"/><w:basedOn w:val=\"Normal\"/><w:next w:val=\"Normal\"/><w:pPr><w:tabs><w:tab w:val=\"right\" w:leader=\"dot\" w:pos=\"10070\"/></w:tabs><w:spacing w:before=\"200\"/><w:jc w:val=\"left\"/></w:pPr><w:rPr><w:b/><w:caps/><w:color w:val=\"800000\"/></w:rPr></w:style>" +
        "<w:style w:type=\"paragraph\" w:styleId=\"TDC2\"><w:name w:val=\"toc 2\"/><w:basedOn w:val=\"Normal\"/><w:next w:val=\"Normal\"/><w:pPr><w:tabs><w:tab w:val=\"right\" w:leader=\"dot\" w:pos=\"10070\"/></w:tabs><w:ind w:left=\"240\"/><w:jc w:val=\"left\"/></w:pPr><w:rPr><w:caps/><w:sz w:val=\"22\"/></w:rPr></w:style>" +
        "<w:style w:type=\"paragraph\" w:styleId=\"TDC3\"><w:name w:val=\"toc 3\"/><w:basedOn w:val=\"Normal\"/><w:next w:val=\"Normal\"/><w:pPr><w:tabs><w:tab w:val=\"right\" w:leader=\"dot\" w:pos=\"10070\"/></w:tabs><w:ind w:left=\"480\"/><w:jc w:val=\"left\"/></w:pPr><w:rPr><w:sz w:val=\"22\"/></w:rPr></w:style>" +
        "<w:style w:type=\"paragraph\" w:styleId=\"Prrafodelista\"><w:name w:val=\"List Paragraph\"/><w:basedOn w:val=\"Normal\"/><w:qFormat/><w:pPr><w:ind w:left=\"720\"/></w:pPr></w:style>" +
        "</w:styles>";
}

/// <summary>Medidas en pixeles de una imagen, leyendo solo su cabecera.</summary>
public static class MedidasImagen
{
    public static (int Ancho, int Alto) Pixeles(byte[] b)
    {
        try
        {
            // PNG: IHDR en el byte 16.
            if (b.Length > 24 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47)
            {
                return (BigEndian(b, 16), BigEndian(b, 20));
            }

            // GIF: ancho y alto en little endian a partir del byte 6.
            if (b.Length > 10 && b[0] == 'G' && b[1] == 'I' && b[2] == 'F')
            {
                return (b[6] | (b[7] << 8), b[8] | (b[9] << 8));
            }

            // BMP: ancho y alto (int32) en los bytes 18 y 22.
            if (b.Length > 26 && b[0] == 'B' && b[1] == 'M')
            {
                return (BitConverter.ToInt32(b, 18), Math.Abs(BitConverter.ToInt32(b, 22)));
            }

            // JPEG: se buscan los marcadores SOF0..SOF15 (menos DHT, JPG y DAC).
            if (b.Length > 4 && b[0] == 0xFF && b[1] == 0xD8)
            {
                var i = 2;

                while (i + 9 < b.Length)
                {
                    if (b[i] != 0xFF)
                    {
                        i++;
                        continue;
                    }

                    var m = b[i + 1];
                    var largo = (b[i + 2] << 8) | b[i + 3];

                    if (m is >= 0xC0 and <= 0xCF && m != 0xC4 && m != 0xC8 && m != 0xCC)
                    {
                        return ((b[i + 7] << 8) | b[i + 8], (b[i + 5] << 8) | b[i + 6]);
                    }

                    i += 2 + largo;
                }
            }
        }
        catch (ArgumentException)
        {
        }

        // EMF: su tamaño en el papel (centesimas de mm); solo importa la proporcion.
        if (ImagenVectorial.Medidas(b) is { Ancho: > 0 } emf)
        {
            return emf;
        }

        // Sin medidas (TIFF...): 6 x 4.5 pulgadas a 96 ppp.
        return (576, 432);
    }

    private static int BigEndian(byte[] b, int i) => (b[i] << 24) | (b[i + 1] << 16) | (b[i + 2] << 8) | b[i + 3];

    private static bool EsPng(byte[] b) =>
        b.Length > 33 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47 && b[4] == 0x0D && b[5] == 0x0A && b[6] == 0x1A && b[7] == 0x0A;

    /// <summary>
    /// El PNG con sus «ppp» (el trozo pHYs, en pixeles por metro): los que le tocan por lo que mide en la pagina
    /// (pixeles / pulgadas en el Word). Word lo dibuja al tamaño de su wp:extent de todos modos, pero con los ppp
    /// bien puestos «Restablecer tamaño», Propiedades y los programas que leen el PNG suelto lo ven del tamaño
    /// en que va (y no a 96 ppp, enorme). Si no es un PNG o esta mal formado, se devuelve tal cual.
    /// </summary>
    public static byte[] ConResolucion(byte[] png, double ppp)
    {
        if (!EsPng(png) || !(ppp > 1 && ppp < 100_000))
        {
            return png;
        }

        var trozos = Trozos(png);

        if (trozos is null || trozos.Count == 0 || trozos[0].Tipo != "IHDR")
        {
            return png;
        }

        var ppm = (uint)Math.Round(ppp / 0.0254);
        var phys = new byte[9];
        EscribirBigEndian(phys, 0, ppm);
        EscribirBigEndian(phys, 4, ppm);
        phys[8] = 1; // la unidad: el metro

        using var ms = new MemoryStream(png.Length + 21);
        ms.Write(png, 0, 8);

        foreach (var (tipo, inicio, largo) in trozos)
        {
            if (tipo == "pHYs")
            {
                continue;
            }

            ms.Write(png, inicio, largo);

            if (tipo == "IHDR")
            {
                EscribirTrozo(ms, "pHYs", phys);
            }
        }

        return ms.ToArray();
    }

    /// <summary>Los ppp que dice el PNG (su pHYs en metros), o null si no los dice.</summary>
    public static double? Resolucion(byte[] png)
    {
        if (!EsPng(png) || Trozos(png) is not { } trozos)
        {
            return null;
        }

        foreach (var (tipo, inicio, largo) in trozos)
        {
            if (tipo == "pHYs" && largo == 21 && png[inicio + 16] == 1)
            {
                return (uint)BigEndian(png, inicio + 8) * 0.0254;
            }
        }

        return null;
    }

    /// <summary>Los trozos del PNG: su tipo, donde empieza (en su largo) y cuanto mide todo (largo + tipo + datos + CRC). Null si esta mal.</summary>
    private static List<(string Tipo, int Inicio, int Largo)>? Trozos(byte[] png)
    {
        var res = new List<(string, int, int)>();
        var i = 8;

        while (i + 12 <= png.Length)
        {
            var n = BigEndian(png, i);

            if (n < 0 || n > png.Length - i - 12)
            {
                return null;
            }

            var tipo = System.Text.Encoding.ASCII.GetString(png, i + 4, 4);
            res.Add((tipo, i, n + 12));
            i += n + 12;

            if (tipo == "IEND")
            {
                return res;
            }
        }

        return i == png.Length ? res : null;
    }

    private static void EscribirTrozo(Stream s, string tipo, byte[] datos)
    {
        var cabeza = new byte[8];
        EscribirBigEndian(cabeza, 0, (uint)datos.Length);
        System.Text.Encoding.ASCII.GetBytes(tipo, 0, 4, cabeza, 4);
        s.Write(cabeza, 0, 8);
        s.Write(datos, 0, datos.Length);
        var crc = 0xFFFFFFFFu;
        crc = Crc(crc, cabeza, 4, 4);
        crc = Crc(crc, datos, 0, datos.Length);
        var fin = new byte[4];
        EscribirBigEndian(fin, 0, crc ^ 0xFFFFFFFFu);
        s.Write(fin, 0, 4);
    }

    private static void EscribirBigEndian(byte[] b, int i, uint v)
    {
        b[i] = (byte)(v >> 24);
        b[i + 1] = (byte)(v >> 16);
        b[i + 2] = (byte)(v >> 8);
        b[i + 3] = (byte)v;
    }

    private static readonly uint[] TablaCrc = Enumerable.Range(0, 256).Select(n =>
    {
        var c = (uint)n;

        for (var k = 0; k < 8; k++)
        {
            c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
        }

        return c;
    }).ToArray();

    private static uint Crc(uint crc, byte[] b, int desde, int cuantos)
    {
        for (var i = desde; i < desde + cuantos; i++)
        {
            crc = TablaCrc[(crc ^ b[i]) & 0xFF] ^ (crc >> 8);
        }

        return crc;
    }
}
