using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;

// ============================================================================
//  LO QUE ANTES MANDABA LOS BOTONES A EXCEL, HECHO POR CADLINK (y guardado como lo guardaria Excel)
//
//  Lo que pidio el usuario: «los botones de las macros del análisis dinámico no deben abrir ningún Excel
//  al picarles, lo debe hacer directamente CadLink; todas las macros que vengan de Excel ... se deben
//  adecuar para que solo se ejecuten directamente en CadLink». Aqui se corren los botones de los libros
//  de la empresa que usaban lo que CadLink no hacia (hojas nuevas, copiadas y borradas; formato
//  condicional; graficas; insertar y borrar renglones; las capturas a Word), con el ETABS de prueba, se
//  guarda el libro y se revisa lo que quedo contra lo que haria Excel (el resultado esperado esta escrito
//  aqui a mano, del comportamiento documentado de Excel), y que el archivo es un paquete bien hecho:
//  cada relacion lleva a una parte que esta, cada parte tiene su tipo, los sheetId no se repiten, los
//  nombres locales apuntan a una hoja que existe y las macros del libro son las mismas (el mismo
//  xl/vbaProject.bin).
// ============================================================================

internal static class PruebaSinExcel
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    public static void Todo(string hojas, string salida, Action<string, bool, string> check)
    {
        _check = check;
        Sismo(hojas, salida);
        Cadenas(hojas, salida);
        Muros(hojas, salida);
        HojasYReferencias(hojas, salida);
    }

    // ------------------------------------------------------------------ el libro de sismo

    private static void Sismo(string hojas, string salida)
    {
        const string libro = "1. ANALISIS SISMICO DINAMICO.xlsm";
        Console.WriteLine($"[sin Excel] {libro}: irregularidades, cortantes con sus gráficas, distorsiones");
        var copia = Path.Combine(salida, "sin-excel-" + libro);
        File.Copy(Path.Combine(hojas, libro), copia, overwrite: true);
        var vbaAntes = Huella(copia, "xl/vbaProject.bin");
        var hojasAntes = NombresDeHojas(copia);
        Inventario.ModeloDePrueba();

        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);
        var host = new Anfitrion();

        // 0. Los cortantes de entrepiso (antes que las irregularidades, que dejan elegidos en ETABS sus casos estáticos para las tablas).
        var r2 = macros.Correr("StoryShears_TABLA_NUMERICA_GRAFICA_FISICA", calc, fmt, copia, host, "MOMENTOS TORSIONANTES DINAMICO");
        Check($"FUERZA CORTANTE: la macro terminó en CadLink ({r2.Estado})", r2.Estado == EstadoMacro.Terminada, $"{r2.Mensaje} en {r2.Donde}");

        // 1. Las irregularidades: la primera vez la tabla esta vacia (no hay respaldo); la segunda, Excel borra
        //    IRREG_RESPALDO y copia la hoja (ws.Copy After:=ws) con ese nombre, oculta. En medio la macro agrega y
        //    borra la hoja tmpMedidaAlto para medir el alto de los textos.
        var primera = new List<string>();

        foreach (var vez in new[] { 1, 2 })
        {
            var r = macros.Correr("Crear_Y_Llenar_Desde_ETABS", calc, fmt, copia, host, "IRREGULARIDADES");
            Check($"IRREGULARIDADES, vez {vez}: la macro terminó en CadLink ({r.Estado}, {r.Pasos} instrucciones)", r.Estado == EstadoMacro.Terminada, $"{r.Mensaje} en {r.Donde}");

            if (vez == 1)
            {
                primera = Enumerable.Range(1, 120).SelectMany(f => Enumerable.Range(2, 8).Select(c => Convert.ToString(calc.Valor("IRREGULARIDADES", f, c), Inv) ?? string.Empty)).ToList();
            }
        }

        var tabla = calc.Hoja("IRREGULARIDADES")!;
        var respaldo = calc.Hoja("IRREG_RESPALDO");
        Check("la copia de respaldo es una hoja nueva (la de antes se borró): IRREG_RESPALDO", respaldo is not null && respaldo.Indice >= hojasAntes.Count,
            respaldo is null ? "no está" : "es la del archivo (Indice " + respaldo.Indice + ")");
        Check("no quedó la hoja de medir (tmpMedidaAlto): la macro la agregó y la borró", calc.Hoja("tmpMedidaAlto") is null);
        Check("las hojas son las mismas que antes, en el mismo orden", calc.Hojas.Select(h => h.Nombre).SequenceEqual(hojasAntes),
            string.Join(", ", calc.Hojas.Select(h => h.Nombre)));

        string V(HojaCalculo h, int f, int c) => Convert.ToString(calc.Valor(h.Nombre, f, c), Inv) ?? string.Empty;
        var iguales = respaldo is not null && Enumerable.Range(1, 120).SelectMany(f => Enumerable.Range(2, 8).Select(c => V(respaldo, f, c))).SequenceEqual(primera);
        Check("el respaldo tiene la tabla de la primera vez (columnas B:I, 120 renglones)", iguales);

        var r3 = macros.Correr("ETABS_Actualizar_Todo", calc, fmt, copia, host, "DESPLAZAMIENTOS HORIZONTALES");
        Check($"DISTORSIONES SERVICIO Y COLAPSO: la macro terminó en CadLink ({r3.Estado})", r3.Estado == EstadoMacro.Terminada, $"{r3.Mensaje} en {r3.Donde}");

        calc.Guardar(copia);
        Paquete(copia, libro);
        Check("las macros del libro guardado son las mismas (xl/vbaProject.bin igual)", Huella(copia, "xl/vbaProject.bin") == vbaAntes);

        var otra = LibroConFormato.Abrir(copia);
        var nombres = otra.Hojas.Select(h => h.Nombre).ToList();
        Check("al abrirlo otra vez, mismas hojas y mismo orden", nombres.SequenceEqual(hojasAntes), string.Join(", ", nombres));
        Check("IRREG_RESPALDO sigue oculta, como la dejó la macro (xlSheetHidden)", otra.Info("IRREG_RESPALDO")?.Oculta == true);
        var calc2 = LibroCalculo.Abrir(copia);
        Check("y el respaldo se vuelve a leer con la tabla", calc2.Hoja("IRREG_RESPALDO") is { } r0 && calc2.Valor("IRREG_RESPALDO", 5, 2) is not null
            && Convert.ToString(calc2.Valor("IRREG_RESPALDO", 5, 2), Inv) == primera[(4 * 8) + 0]);

        // Los botones del respaldo (sus formas de VML) se copiaron con otro o:idmap.
        var botones = BotonesMacro.Leer(copia);
        Check("el respaldo conserva sus botones (copiados con la hoja)", botones.TryGetValue("IRREG_RESPALDO", out var br) && br.Count >= 2,
            botones.TryGetValue("IRREG_RESPALDO", out var b2) ? b2.Count.ToString(Inv) : "ninguno");

        // Las graficas: Excel dibuja una por direccion en STORY SHEARS (Story Shear - SX_DIN y - SY_DIN), de dispersion con
        // lineas, con los valores de la tabla que escribe la macro.
        var graficas = otra.Hoja("STORY SHEARS")?.Graficas ?? new List<GraficaExcel>();
        Check($"STORY SHEARS tiene las dos gráficas de la macro ({string.Join(" / ", graficas.Select(g => g.Titulo))})",
            graficas.Count == 2 && graficas.All(g => g.Tipo == "dispersion" && g.Titulo.StartsWith("Story Shear - ", StringComparison.Ordinal)));
        Check("cada una con su serie de cortantes (de las celdas de STORY SHEARS) y la de etiquetas",
            graficas.All(g => g.Series.Count == 2 && g.Series[0].RefY.Contains("STORY SHEARS", StringComparison.Ordinal)),
            string.Join(" | ", graficas.SelectMany(g => g.Series.Select(s => s.Nombre + ": " + s.RefX + " → " + s.RefY))));
        var cortantes = graficas.Count > 0 && GraficasDeHoja.Referencia(graficas[0].Series[0].RefX, "STORY SHEARS") is { } rx
            ? Enumerable.Range(rx.Rango.Fila1, rx.Rango.Filas).Select(f => calc2.Valor(rx.Hoja, f, rx.Rango.Columna1)).OfType<double>().ToList()
            : new List<double>();
        Check($"y los cortantes de SX_DIN que dibuja salen de ETABS ({string.Join(", ", cortantes.Select(v => v.ToString("0.##", Inv)))})", cortantes.Count(v => v > 0) >= 3);

        // El formato condicional: el veredicto de las irregularidades en verde / rojo / amarillo (como Excel: un
        // <conditionalFormatting> por regla y un <dxf> con la fuente y el relleno).
        var xml = Parte(copia, ParteDeHoja(copia, "IRREGULARIDADES"));
        var reglas = Regex.Matches(xml, "<cfRule\\b[^>]*>").Select(m => m.Value).ToList();
        Check($"IRREGULARIDADES lleva el formato condicional de la macro ({reglas.Count} reglas)",
            reglas.Any(r => r.Contains("type=\"cellIs\"") && r.Contains("operator=\"equal\"")) && reglas.Any(r => r.Contains("type=\"containsText\"")));
        Check("«CUMPLE» en verde: la regla compara con \"CUMPLE\" y su dxf pone C6EFCE de fondo y 006100 la letra",
            Regex.IsMatch(xml, "<cfRule[^>]*type=\"cellIs\"[^>]*dxfId=\"(\\d+)\"[^>]*operator=\"equal\"[^>]*><formula>&quot;CUMPLE&quot;</formula>")
            && Dxf(copia, Regex.Match(xml, "<cfRule[^>]*dxfId=\"(\\d+)\"[^>]*operator=\"equal\"[^>]*><formula>&quot;CUMPLE&quot;</formula>").Groups[1].Value) is { } d
            && d.Contains("FFC6EFCE") && d.Contains("FF006100"));
        var prioridades = Regex.Matches(xml, "<cfRule\\b[^>]*\\bpriority=\"(\\d+)\"").Select(m => int.Parse(m.Groups[1].Value, Inv)).ToList();
        Check("las prioridades no se repiten (1, 2, 3...)", prioridades.Count > 0 && prioridades.Distinct().Count() == prioridades.Count);
    }

    // ------------------------------------------------------------------ cadenas y castillos

    /// <summary>
    /// «Agregar K» y «Quitar renglones en blanco» de 6. Cadenas y Castillos: insertan y borran el renglon de las dos
    /// tablas (columnas B a N) con Range.Insert Shift:=xlDown / Range.Delete Shift:=xlUp. Lo esperado es lo que hace
    /// Excel (escrito a mano): las celdas de B a N se recorren, las formulas siguen a sus celdas (el ID de la tabla 2,
    /// «=IF($B15="","",$B15)», sigue al suyo), la tabla de varillas de P a U no se mueve, las combinadas de la tabla
    /// 2 bajan o suben con ella y el area de impresion (dos areas) crece o se achica.
    /// </summary>
    private static void Cadenas(string hojas, string salida)
    {
        const string libro = "6. Cadenas y Castillos.xlsm";
        const string hoja = "Cadenas y Castillos";
        Console.WriteLine($"[sin Excel] {libro}: «Agregar K» y «Quitar renglones en blanco» (Range.Insert / Range.Delete)");

        foreach (var caso in new[] { "AgregarK", "QuitarRenglonesEnBlanco" })
        {
            var copia = Path.Combine(salida, "sin-excel-" + caso + ".xlsm");
            File.Copy(Path.Combine(hojas, libro), copia, overwrite: true);
            var vbaAntes = Huella(copia, "xl/vbaProject.bin");
            var calc = LibroCalculo.Abrir(copia);
            var r = MacrosDelLibro.Leer(copia).Correr(caso, calc, LibroConFormato.Abrir(copia), copia, new Anfitrion(), hoja);
            Check($"«{caso}» terminó en CadLink ({r.Estado}, {r.Pasos} instrucciones)", r.Estado == EstadoMacro.Terminada, $"{r.Mensaje} en {r.Donde}");
            calc.Guardar(copia);
            Paquete(copia, caso);
            Check($"«{caso}»: las macros del libro son las mismas", Huella(copia, "xl/vbaProject.bin") == vbaAntes);

            var c2 = LibroCalculo.Abrir(copia);
            string V(int f, int c) => Convert.ToString(c2.Valor(hoja, f, c), Inv) ?? string.Empty;
            string F(int f, int c) => Regex.Match(Parte(copia, ParteDeHoja(copia, hoja)), "<c r=\"" + LibroConFormato.NombreColumna(c) + f + "\"[^>]*>(?:(?!</c>).)*?<f>([^<]*)</f>", RegexOptions.Singleline) is { Success: true } m
                ? System.Net.WebUtility.HtmlDecode(m.Groups[1].Value)
                : string.Empty;
            var wb = Parte(copia, "xl/workbook.xml");
            var area = System.Net.WebUtility.HtmlDecode(Regex.Match(wb, "<definedName name=\"_xlnm.Print_Area\"[^>]*>(.*?)</definedName>").Groups[1].Value).Replace("&apos;", "'");
            var combinadas = Regex.Matches(Parte(copia, ParteDeHoja(copia, hoja)), "<mergeCell ref=\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToHashSet();

            string S(string ruta, int f, int c) => Regex.Match(Parte(ruta, ParteDeHoja(ruta, hoja)), "<c r=\"" + LibroConFormato.NombreColumna(c) + f + "\"(?:\\s+s=\"(\\d+)\")?").Groups[1].Value;
            var plantilla = Path.Combine(hojas, libro);

            if (caso == "AgregarK")
            {
                Check($"el formato se fue con las celdas: el encabezado ID de la tabla 2 (B38) tiene el estilo que tenía en B37 ({S(copia, 38, 2)} = {S(plantilla, 37, 2)}) y el renglón nuevo el de arriba ({S(copia, 26, 7)} = {S(plantilla, 25, 7)})",
                    S(copia, 38, 2) == S(plantilla, 37, 2) && S(copia, 26, 7) == S(plantilla, 25, 7) && S(copia, 38, 2).Length > 0);
                // q = 26 (después de K-11): se inserta en B26:N26 y en la tabla 2 (que ya bajó a 38) en B50:N50.
                Check($"K-12 quedó en el renglón 26 y CC-1 bajó al 27 ({V(26, 2)}, {V(27, 2)}, CI-1 en {V(30, 2)})", V(26, 2) == "K-12" && V(27, 2) == "CC-1" && V(30, 2) == "CI-1");
                Check($"la fórmula de G26 (copiada de G25) y la de G27 (la de CC-1, que bajó) son las de su renglón ({F(26, 7)} · {F(27, 7)})",
                    F(26, 7) == "IF(OR($B26=\"\",C26=\"\",D26=\"\"),\"\",0.2*(F26/$E$6)*C26*D26)" && F(27, 7) == "IF(OR($B27=\"\",C27=\"\",D27=\"\"),\"\",0.2*(F27/$E$6)*C27*D27)");
                Check($"la tabla 2 bajó un renglón (su ID en B38) y su primer renglón sigue a K-1 ({F(39, 2)} = {V(39, 2)})", V(38, 2) == "ID" && F(39, 2) == "IF($B15=\"\",\"\",$B15)" && V(39, 2) == "K-1");
                Check($"el renglón nuevo de la tabla 2 (B50) sigue a K-12 y el de CC-1 (B51) al suyo ({F(50, 2)} = {V(50, 2)} · {F(51, 2)} = {V(51, 2)})",
                    F(50, 2) == "IF($B26=\"\",\"\",$B26)" && V(50, 2) == "K-12" && F(51, 2) == "IF($B27=\"\",\"\",$B27)" && V(51, 2) == "CC-1");
                Check($"la d de la tabla 2 (D39) sigue a su renglón y al de la tabla 1 ({F(39, 4)})", F(39, 4) == "IF(OR($B39=\"\",D15=\"\"),\"\",D15-E15)");
                Check($"la tabla de varillas (P:U) no se movió (Q19 = {F(19, 17)})", F(19, 17) == "P19/8*2.54");
                Check($"el área de impresión crece con las tablas: {area}", area == "'Cadenas y Castillos'!$B$2:$N$35,'Cadenas y Castillos'!$B$37:$N$59");
                Check("las combinadas de la tabla 2 bajaron con ella (B37:N37, J38:K38; la de K-12 en J50:K50 y la de CC-1 en J51:K51); las de arriba no",
                    combinadas.IsSupersetOf(new[] { "B37:N37", "J38:K38", "J50:K50", "J51:K51", "B13:N13" }) && !combinadas.Contains("B36:N36"),
                    string.Join(" ", combinadas.Where(x => x.StartsWith("B", StringComparison.Ordinal) || x.StartsWith("J5", StringComparison.Ordinal))));
            }
            else
            {
                var ids = Enumerable.Range(15, 10).Select(f => V(f, 2)).ToList();
                var esperado = new[] { "K-1", "K-2", "K-3", "K-4", "K-5", "K-6", "CC-1", "CC-2", "CD-1", "CI-1" };
                Check($"quita K-7 a K-11 (sin t ni h) y los renglones 30 a 34 (sin ID): quedan {string.Join(" ", ids)}",
                    ids.SequenceEqual(esperado) && V(25, 2).Length == 0 && V(27, 2) == "ID");
                Check($"la tabla 2 subió (su ID en B27) con los mismos renglones, que siguen a los suyos ({F(28, 2)} = {V(28, 2)} … {F(37, 2)} = {V(37, 2)})",
                    F(28, 2) == "IF($B15=\"\",\"\",$B15)" && V(28, 2) == "K-1" && F(37, 2) == "IF($B24=\"\",\"\",$B24)" && V(37, 2) == "CI-1" && V(38, 2).Length == 0);
                Check($"el área de impresión se achica con las tablas: {area}", area == "'Cadenas y Castillos'!$B$2:$N$24,'Cadenas y Castillos'!$B$26:$N$37");
                Check("las combinadas de la tabla 2 subieron con ella (B26:N26, J27:K27 … J37:K37) y las de los renglones borrados se fueron",
                    combinadas.IsSupersetOf(new[] { "B26:N26", "J27:K27", "J37:K37" }) && !combinadas.Contains("J38:K38") && !combinadas.Contains("B36:N36"),
                    string.Join(" ", combinadas.Where(x => x.StartsWith("J", StringComparison.Ordinal) || x.StartsWith("B", StringComparison.Ordinal))));
            }
        }
    }

    // ------------------------------------------------------------------ Rev. Muros.Mampo

    /// <summary>
    /// Los diagramas P-M (graficas de Excel; «GRÁFICAS P-M» agrega su hoja) y «CAPTURAS DE HOJAS A WORD» (Word) de
    /// Rev. Muros.Mampo, con los muros de ejemplo de la plantilla. Lo esperado (como Excel): DIBUJAR un muro dos veces
    /// deja una sola grafica «DiagramaPM» (la macro borra la anterior); «GRÁFICAS P-M» con «2 = todos» agrega la hoja
    /// GRAFICAS P-M despues de DIAGRAMA P-M con una grafica por muro de concreto; las capturas dejan un .docx junto al
    /// libro con un titulo y una imagen vectorial (EMF) por hoja capturada (las que dice el cuadro final de la macro), sin portada.
    /// </summary>
    private static void Muros(string hojas, string salida)
    {
        const string libro = "Rev. Muros.Mampo.xlsm";
        Console.WriteLine($"[sin Excel] {libro}: diagramas P-M (gráficas, hoja nueva) y «CAPTURAS DE HOJAS A WORD»");
        var carpeta = Path.Combine(salida, "sin-excel-muros");
        Directory.CreateDirectory(carpeta);

        foreach (var viejo in Directory.GetFiles(carpeta, "Memoria_Capturas_*.docx"))
        {
            File.Delete(viejo);
        }

        var copia = Path.Combine(carpeta, libro);
        File.Copy(Path.Combine(hojas, libro), copia, overwrite: true);
        var vbaAntes = Huella(copia, "xl/vbaProject.bin");
        var hojasAntes = NombresDeHojas(copia);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);

        ResultadoMacro Correr(string macro, params string?[] respuestas)
        {
            var host = new AnfitrionConRespuestas(respuestas);
            var r = macros.Correr(macro, calc, fmt, copia, host, "PANEL");
            Ultimo = host.Mensajes.LastOrDefault() ?? string.Empty;
            return r;
        }

        var r1 = Correr("Diagrama_PM_Todos");
        Check($"«DIAGRAMA P-M (MUROS DE CONCRETO)» terminó en CadLink ({r1.Estado}): {Ultimo.Split('\n')[0]}", r1.Estado == EstadoMacro.Terminada && Ultimo.StartsWith("Diagrama P-M calculado", StringComparison.Ordinal), $"{r1.Mensaje} en {r1.Donde}");

        foreach (var vez in new[] { 1, 2 })
        {
            var r2 = Correr("Diagrama_PM_Muro");
            Check($"«DIAGRAMA P-M DE UN MURO», vez {vez}: terminó en CadLink ({r2.Estado})", r2.Estado == EstadoMacro.Terminada, $"{r2.Mensaje} en {r2.Donde} · {Ultimo}");
        }

        var r3 = Correr("Diagrama_PM_Graficas", "2");
        var creadas = Regex.Match(Ultimo, "Graficas P-M creadas: (\\d+)") is { Success: true } mc ? int.Parse(mc.Groups[1].Value, Inv) : -1;
        Check($"«GRÁFICAS P-M (VARIOS MUROS)» con «2 = todos» terminó en CadLink ({r3.Estado}): {creadas} gráficas", r3.Estado == EstadoMacro.Terminada && creadas > 0, $"{r3.Mensaje} en {r3.Donde} · {Ultimo}");
        var lugar = calc.Hojas.Select(h => h.Nombre).ToList().IndexOf("GRAFICAS P-M");
        Check($"la hoja GRAFICAS P-M es nueva y va después de DIAGRAMA P-M (lugar {lugar + 1})", lugar > 0 && calc.Hojas[lugar - 1].Nombre == "DIAGRAMA P-M");

        var r4 = Correr("Capturas_a_Word", "8");
        var capturas = Regex.Match(Ultimo, "Capturas en Word\\s*:\\s*(\\d+)") is { Success: true } mw ? int.Parse(mw.Groups[1].Value, Inv) : -1;
        Check($"«CAPTURAS DE HOJAS A WORD» (8 = todas) terminó en CadLink, sin Word ({r4.Estado}): {capturas} capturas", r4.Estado == EstadoMacro.Terminada && capturas > 0, $"{r4.Mensaje} en {r4.Donde} · {Ultimo}");
        var docx = Directory.GetFiles(carpeta, "Memoria_Capturas_*.docx").FirstOrDefault()
                   ?? Directory.GetFiles(Path.GetDirectoryName(carpeta)!, "*Memoria_Capturas_*.docx").FirstOrDefault();
        Check("el .docx quedó junto al libro (Memoria_Capturas_AAAAMMDD_HHMM.docx)", docx is not null, string.Join(", ", Directory.GetFiles(carpeta)));

        if (docx is not null)
        {
            string documento;

            using (var z = ZipFile.OpenRead(docx))
            using (var rd = new StreamReader(z.GetEntry("word/document.xml")!.Open()))
            {
                documento = rd.ReadToEnd();
            }

            // Desde la ronda 9 cada captura va como imagen vectorial (EMF) que dibuja CadLink, no como tabla.
            var imagenes = Regex.Matches(documento, "name=\"hoja.emf\"").Count;
            var tablas = Regex.Matches(documento, "<w:tbl>").Count;
            int emfs;

            using (var z = ZipFile.OpenRead(docx))
            {
                emfs = z.Entries.Count(e => e.FullName.StartsWith("word/media/", StringComparison.Ordinal) && e.FullName.EndsWith(".emf", StringComparison.Ordinal));
            }

            var texto = string.Concat(Regex.Matches(documento, "<w:t(?:\\s[^>]*)?>([^<]*)</w:t>").Select(m => m.Groups[1].Value + " "));
            Check($"el documento lleva una imagen (EMF) por captura ({imagenes} de {capturas}, {emfs} EMF), ninguna tabla, con el título de cada una, sin la portada de la memoria",
                imagenes == capturas && emfs == capturas && tablas == 0 && texto.Contains("MEMORIA DE CALCULO - REVISION DE MUROS NTC 2023", StringComparison.Ordinal)
                && texto.Contains("PLANTA BAJA - Cargas verticales  (CV-PB)", StringComparison.Ordinal) && !texto.Contains("MEMORIA DE CÁLCULO", StringComparison.Ordinal),
                texto.Length > 300 ? texto[..300] : texto);
        }

        calc.Guardar(copia);
        Paquete(copia, libro);
        Check($"{libro}: las macros del libro guardado son las mismas", Huella(copia, "xl/vbaProject.bin") == vbaAntes);
        var otra = LibroConFormato.Abrir(copia);
        var nombres = otra.Hojas.Select(h => h.Nombre).ToList();
        Check("al abrirlo otra vez: las hojas de antes y GRAFICAS P-M después de DIAGRAMA P-M",
            nombres.Where(n => n != "GRAFICAS P-M").SequenceEqual(hojasAntes) && nombres.IndexOf("GRAFICAS P-M") == nombres.IndexOf("DIAGRAMA P-M") + 1, string.Join(", ", nombres));
        var graficas = otra.Hoja("GRAFICAS P-M")?.Graficas ?? new List<GraficaExcel>();
        Check($"GRAFICAS P-M tiene sus {creadas} gráficas de dispersión, cada una con el diagrama FR y el punto (Mu, Pu)",
            graficas.Count == creadas && graficas.All(g => g.Tipo == "dispersion" && g.Series.Count == 2 && g.Series[0].Nombre == "Diagrama FR"),
            string.Join(" | ", graficas.Select(g => g.Titulo.Split(' ')[0] + ":" + g.Series.Count)));
        var diagrama = otra.Hoja("DIAGRAMA P-M")?.Graficas ?? new List<GraficaExcel>();
        Check($"DIAGRAMA P-M tiene una sola gráfica «DiagramaPM» (la macro borra la anterior antes de dibujar): {diagrama.Count(g => g.Nombre == "DiagramaPM")}",
            diagrama.Count(g => g.Nombre == "DiagramaPM") == 1, string.Join(", ", diagrama.Select(g => g.Nombre)));
    }

    // ------------------------------------------------------------------ hojas: las referencias siguen a la hoja

    private const string CodigoDeHojas = """
        Sub Probar()
            Dim w As Worksheet, h1 As Worksheet
            Set h1 = Worksheets(1)
            Set w = Worksheets.Add(After:=h1)
            h1.Range("Z9").Value = w.Name & "|" & w.Index & "|" & ActiveSheet.Name & "|" & Worksheets.Count
            w.Name = "Nueva"
            w.Range("A1").Value = 7
            h1.Range("Z1").Formula = "=Nueva!A1*2"
            w.Name = "Otra hoja"
            h1.Range("Z2").Value = "F:" & h1.Range("Z1").Formula
            h1.Range("Z4").Value = h1.Range("Z1").Value
            w.Copy After:=w
            h1.Range("Z5").Value = Worksheets(3).Name & "|" & Worksheets(3).Range("A1").Value
            Application.DisplayAlerts = False
            w.Delete
            h1.Range("Z3").Value = "F:" & h1.Range("Z1").Formula
            h1.Range("Z6").Value = Worksheets.Count & "|" & Worksheets(2).Name
            On Error Resume Next
            Worksheets(2).Name = "Cadenas y Castillos"
            h1.Range("Z7").Value = Err.Number
            Err.Clear
            Worksheets(2).Name = "mal:nombre"
            h1.Range("Z8").Value = Err.Number
        End Sub
        """;

    /// <summary>
    /// Worksheets.Add, ws.Name, ws.Copy y ws.Delete con las formulas de otra hoja que las leen. Lo esperado (Excel):
    /// Add pone «Hoja1»… despues de la que digan y la deja activa; al renombrar, la formula «=Nueva!A1*2» pasa a
    /// «='Otra hoja'!A1*2» (con comillas porque lleva espacio); la copia se llama «Otra hoja (2)» y trae sus valores;
    /// al borrar la hoja, la formula queda «=#REF!*2»; un nombre repetido o con «:» da el error 1004.
    /// </summary>
    private static void HojasYReferencias(string hojas, string salida)
    {
        Console.WriteLine("[sin Excel] Worksheets.Add, ws.Name, ws.Copy y ws.Delete, con las fórmulas que las leen");
        var copia = Path.Combine(salida, "sin-excel-hojas.xlsm");
        File.Copy(Path.Combine(hojas, "6. Cadenas y Castillos.xlsm"), copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        string? falla = null;
        var hilo = new Thread(() =>
        {
            try
            {
                var host = new AnfitrionConRespuestas(Array.Empty<string?>());
                var excel = new ExcelVba(calc, fmt, ProyectoVba.Leer(copia), copia, host, "Cadenas y Castillos");
                var it = new Interprete(new[] { Analizador.Leer("Prueba", CodigoDeHojas, false) }, host) { Excel = excel };
                excel.Interprete = it;
                it.Correr("Probar");
            }
            catch (Exception e)
            {
                falla = e.GetType().Name + ": " + e.Message;
            }
        }, 64 * 1024 * 1024);
        hilo.Start();
        hilo.Join();
        string V(string celda)
        {
            LibroConFormato.Referencia(celda, out var f, out var c);
            return Convert.ToString(calc.Valor("Cadenas y Castillos", f, c), Inv) ?? string.Empty;
        }

        Check("la macro de prueba terminó", falla is null, falla ?? string.Empty);
        Check($"Worksheets.Add(After:=) pone «Hoja1» en el lugar 2, activa, y el libro tiene 2 hojas ({V("Z9")})", V("Z9") == "Hoja1|2|Hoja1|2");
        Check($"al renombrar la hoja, la fórmula que la lee la sigue, con comillas por el espacio ({V("Z2")}) y da lo mismo ({V("Z4")})", V("Z2") == "F:='Otra hoja'!A1*2" && V("Z4") == "14");
        Check($"la copia se llama «Otra hoja (2)», va después y trae sus valores ({V("Z5")})", V("Z5") == "Otra hoja (2)|7");
        Check($"al borrar la hoja, la fórmula queda con #¡REF! ({V("Z3")}) y el libro con 2 hojas ({V("Z6")})", V("Z3") == "F:=#REF!*2" && V("Z6") == "2|Otra hoja (2)");
        Check($"un nombre que ya tiene otra hoja, o con «:», da el error 1004 ({V("Z7")}, {V("Z8")})", V("Z7") == "1004" && V("Z8") == "1004");
        calc.Guardar(copia);
        Paquete(copia, "la hoja copiada y la borrada");
        Check("al abrirlo otra vez: «Cadenas y Castillos» y «Otra hoja (2)»", NombresDeHojas(copia).SequenceEqual(new[] { "Cadenas y Castillos", "Otra hoja (2)" }),
            string.Join(", ", NombresDeHojas(copia)));
    }

    private static string Ultimo { get; set; } = string.Empty;

    /// <summary>Los cuadros, como el usuario que sigue adelante; los InputBox, con las respuestas dadas (despues, lo que propone la macro).</summary>
    private sealed class AnfitrionConRespuestas : IAnfitrionVba
    {
        private readonly Queue<string?> _respuestas;

        public AnfitrionConRespuestas(IEnumerable<string?> respuestas) => _respuestas = new Queue<string?>(respuestas);

        public List<string> Mensajes { get; } = new();

        public int Mensaje(string texto, int botones, string titulo)
        {
            Mensajes.Add(texto);
            return (botones & 7) is 3 or 4 ? 6 : 1;
        }

        public string? Pedir(string texto, string titulo, string porOmision) => _respuestas.Count > 0 ? _respuestas.Dequeue() : porOmision;

        public void Estado(string? texto)
        {
        }

        public void Anotar(string linea)
        {
        }

        public void Esperar()
        {
        }

        public ObjetoExterno? Crear(string clase) => CadLink.Etabs.ObjetosCsi.Crear(clase, out var i) is { } o ? new ObjetoExterno(o, i) : null;

        public ObjetoExterno? Obtener(string? ruta, string? clase) => CadLink.Etabs.ObjetosCsi.Obtener(ruta, clase, out var i) is { } o ? new ObjetoExterno(o, i) : null;

        public Type? Tipo(string nombre) => CadLink.Etabs.ObjetosCsi.Tipo(nombre);

        public IEnumerable<Type> QuienDeclara(string miembro) => CadLink.Etabs.ObjetosCsi.QuienDeclara(miembro);
    }

    // ------------------------------------------------------------------ el paquete

    /// <summary>
    /// Lo que Excel exige del paquete para abrirlo sin «reparar»: cada relacion lleva a una parte que esta;
    /// cada parte tiene su tipo ([Content_Types]); cada Override es de una parte que esta; sheetId sin repetir;
    /// los localSheetId de los nombres, de una hoja que existe; los o:idmap de los VML, sin repetir.
    /// </summary>
    internal static void Paquete(string ruta, string que)
    {
        using var zip = ZipFile.OpenRead(ruta);
        var partes = new HashSet<string>(zip.Entries.Select(e => e.FullName), StringComparer.OrdinalIgnoreCase);
        string T(string p)
        {
            using var r = new StreamReader(zip.GetEntry(p)!.Open());
            return r.ReadToEnd();
        }

        var tipos = T("[Content_Types].xml");
        var defaults = Regex.Matches(tipos, "<Default\\b[^>]*Extension=\"([^\"]+)\"").Select(m => m.Groups[1].Value.ToLowerInvariant()).ToHashSet();
        var overrides = Regex.Matches(tipos, "<Override\\b[^>]*PartName=\"/([^\"]+)\"").Select(m => m.Groups[1].Value).ToList();
        var malas = new List<string>();

        foreach (var rels in partes.Where(p => p.EndsWith(".rels", StringComparison.OrdinalIgnoreCase)))
        {
            var dueno = rels.Replace("_rels/", string.Empty)[..^5];

            foreach (Match m in Regex.Matches(T(rels), "<Relationship\\b[^>]*>"))
            {
                if (m.Value.Contains("TargetMode=\"External\""))
                {
                    continue;
                }

                var t = Regex.Match(m.Value, "Target=\"([^\"]+)\"").Groups[1].Value;
                var abs = rels == "_rels/.rels" ? t.TrimStart('/') : Absoluta(dueno, t);

                if (!partes.Contains(abs))
                {
                    malas.Add($"{rels} → {t} (no está)");
                }
            }
        }

        foreach (var p in partes.Where(p => !p.EndsWith('/') && p != "[Content_Types].xml"))
        {
            var ext = Path.GetExtension(p).TrimStart('.').ToLowerInvariant();

            if (!defaults.Contains(ext) && !overrides.Contains(p, StringComparer.OrdinalIgnoreCase))
            {
                malas.Add($"{p} (sin tipo)");
            }
        }

        foreach (var o in overrides)
        {
            if (!partes.Contains(o))
            {
                malas.Add($"Override de {o} (no está)");
            }
        }

        var wb = T("xl/workbook.xml");
        var ids = Regex.Matches(wb, "<sheet\\b[^>]*\\bsheetId=\"(\\d+)\"").Select(m => m.Groups[1].Value).ToList();
        var n = ids.Count;

        if (ids.Distinct().Count() != n)
        {
            malas.Add("sheetId repetido");
        }

        foreach (Match m in Regex.Matches(wb, "localSheetId=\"(\\d+)\""))
        {
            if (int.Parse(m.Groups[1].Value, Inv) >= n)
            {
                malas.Add("localSheetId " + m.Groups[1].Value + " de una hoja que no está");
            }
        }

        var nombresHojas = Regex.Matches(wb, "<sheet\\b[^>]*\\bname=\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToList();

        if (nombresHojas.Distinct(StringComparer.OrdinalIgnoreCase).Count() != nombresHojas.Count)
        {
            malas.Add("nombre de hoja repetido");
        }

        var mapas = partes.Where(p => p.EndsWith(".vml", StringComparison.OrdinalIgnoreCase))
            .SelectMany(p => Regex.Matches(T(p), "<o:idmap\\b[^>]*data=\"(\\d+)").Select(m => m.Groups[1].Value)).ToList();

        if (mapas.Distinct().Count() != mapas.Count)
        {
            malas.Add("o:idmap repetido en los VML: " + string.Join(",", mapas));
        }

        Check($"{que}: el archivo guardado es un paquete bien hecho ({partes.Count} partes, {n} hojas)", malas.Count == 0, string.Join("; ", malas.Take(8)));
    }

    private static string Absoluta(string desde, string destino)
    {
        if (destino.StartsWith('/'))
        {
            return destino.TrimStart('/');
        }

        var carpeta = desde.Contains('/') ? desde[..desde.LastIndexOf('/')].Split('/').ToList() : new List<string>();

        foreach (var p in destino.Split('/'))
        {
            if (p == "..")
            {
                carpeta.RemoveAt(carpeta.Count - 1);
            }
            else if (p != ".")
            {
                carpeta.Add(p);
            }
        }

        return string.Join("/", carpeta);
    }

    internal static string Huella(string ruta, string parte)
    {
        using var zip = ZipFile.OpenRead(ruta);
        using var s = zip.GetEntry(parte)!.Open();
        return Convert.ToHexString(SHA256.HashData(s));
    }

    internal static List<string> NombresDeHojas(string ruta) =>
        Regex.Matches(Parte(ruta, "xl/workbook.xml"), "<sheet\\b[^>]*\\bname=\"([^\"]+)\"").Select(m => System.Net.WebUtility.HtmlDecode(m.Groups[1].Value)).ToList();

    internal static string Parte(string ruta, string parte)
    {
        using var zip = ZipFile.OpenRead(ruta);
        using var r = new StreamReader(zip.GetEntry(parte)!.Open());
        return r.ReadToEnd();
    }

    internal static string ParteDeHoja(string ruta, string hoja)
    {
        var wb = Parte(ruta, "xl/workbook.xml");
        var rid = Regex.Match(wb, "<sheet\\b[^>]*\\bname=\"" + Regex.Escape(System.Security.SecurityElement.Escape(hoja)) + "\"[^>]*\\br:id=\"([^\"]+)\"").Groups[1].Value;
        var rels = Parte(ruta, "xl/_rels/workbook.xml.rels");
        var t = Regex.Match(rels, "<Relationship\\b(?=[^>]*\\bId=\"" + rid + "\")[^>]*\\bTarget=\"([^\"]+)\"").Groups[1].Value;
        return t.StartsWith('/') ? t.TrimStart('/') : "xl/" + t;
    }

    private static string? Dxf(string ruta, string indice)
    {
        var estilos = Parte(ruta, "xl/styles.xml");
        var dxfs = Regex.Match(estilos, "<dxfs\\b[^>]*>(.*?)</dxfs>", RegexOptions.Singleline).Groups[1].Value;
        var lista = Regex.Matches(dxfs, "<dxf>.*?</dxf>|<dxf/>", RegexOptions.Singleline).Select(m => m.Value).ToList();
        return int.TryParse(indice, out var i) && i < lista.Count ? lista[i] : null;
    }
}
