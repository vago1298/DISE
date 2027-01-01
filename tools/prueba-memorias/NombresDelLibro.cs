using System.Globalization;
using System.IO.Compression;
using System.Text;
using CadLink.Memorias.Calculo;

namespace CadLink.Pruebas;

// ============================================================================
//  [36] RONDA 23: LOS NOMBRES DEL LIBRO ESCRITOS «[0]!NOMBRE» Y «HOJA!NOMBRE»
//
//  Excel guarda en el archivo un nombre del libro usado desde una formula como «[0]!ACERO» (el libro 0 es el mismo libro) y un
//  nombre de una hoja como «BASEDATOS!CONCRETO». CadLink no entendia el «[0]!» («falta un nombre») y la app mostraba el aviso
//  amarillo «CadLink todavía no calcula todo este libro (ESPECTRO NTC 2023!AG3 …)».
//
//  1. Un libro chico armado aqui: «[0]!Nombre» es el del libro aunque la hoja tenga uno igual; si el libro no lo tiene, el de la
//     unica hoja que lo tiene; «Hoja!Nombre» el de esa hoja y si no, el del libro; «Nombre» el de la hoja de la formula; sin
//     importar mayusculas; «[0]Hoja!A1»; «[1]!Nombre» (de otro libro) no se entiende y la celda conserva lo que guardo Excel.
//  2. «1. ANALISIS SISMICO DINAMICO.xlsm»: ninguna formula que no se entienda (tampoco al revisar todas, como hace la app), y las
//     formulas de AG3:AG6 y AB9:AB39 de ESPECTRO NTC 2023, calculadas por CadLink elemento por elemento, dan lo que guardo Excel.
//  3. Las demas plantillas de Plantillas/Hojas siguen calculando todo.
//
//  «dotnet run -- nombres23» corre solo esta seccion.
//
//  Escrito desde cero para CadLink.
// ============================================================================

internal static class PruebaNombresDelLibro
{
    private const string LibroSismo = "1. ANALISIS SISMICO DINAMICO.xlsm";
    private const string HojaNtc = "ESPECTRO NTC 2023";

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    public static void Todo(string carpetaHojas, string salida, Action<string, bool, string> check)
    {
        _check = check;
        Directory.CreateDirectory(salida);
        LibroChico(salida);
        ElDelSismo(carpetaHojas, salida);
        LasDemas(carpetaHojas);
    }

    private static string Num(object? v) => v switch
    {
        double d => d.ToString("R", CultureInfo.InvariantCulture),
        null => "(vacía)",
        _ => v.ToString() ?? string.Empty,
    };

    // ------------------------------------------------------------------------------------ 1. el libro chico

    private static void LibroChico(string salida)
    {
        // Datos (hoja 0): A1:A3 = 1, 2, 3; B1 = 10. Calc (hoja 1): las formulas.
        // Nombres: G (libro) = Datos!A1:A3; Dup (libro) = Datos!A1 y Dup (de Calc) = Datos!A2; L (de Datos) = Datos!B1;
        // Solo (solo de Datos) = Datos!A3; Doble (de Datos y de Calc): no es unico.
        var formulas = new (string Celda, string Formula, string Guardado)[]
        {
            ("A1", "SUM([0]!G)", "0"),
            ("A2", "[0]!Dup", "0"),
            ("A3", "Dup", "0"),
            ("A4", "Datos!L", "0"),
            ("A5", "[0]!Solo", "0"),
            ("A6", "Calc!Dup", "0"),
            ("A7", "Datos!Dup", "0"),
            ("A8", "[1]!Externo*2", "99"),
            ("A9", "[0]Datos!A2+1", "0"),
            ("A10", "SUM([0]!g)+[0]!dup", "0"),
            ("A11", "ISERROR([0]!Doble)", "0"),
            ("A12", "INDEX(INDEX([0]!G,0,1),2)", "0"),
        };
        var ruta = Path.Combine(salida, "nombres23-libro-chico.xlsx");
        Escribir(ruta, formulas);
        var l = LibroCalculo.Abrir(ruta);
        l.Recalcular();
        l.EsDato("Calc", 1, 1);

        void Igual(string celda, object esperado, string que)
        {
            var fila = int.Parse(celda[1..], CultureInfo.InvariantCulture);
            var v = l.Valor("Calc", fila, 1);
            Check($"Nombres: {que} (Calc!{celda} = {Num(esperado)})", Num(v) == Num(esperado), "dio " + Num(v));
        }

        Igual("A1", 6.0, "«[0]!G» es el nombre del libro");
        Igual("A2", 1.0, "«[0]!Dup» es el del libro aunque la hoja de la fórmula tenga su Dup");
        Igual("A3", 2.0, "«Dup» sin nada es el de la hoja de la fórmula");
        Igual("A4", 10.0, "«Datos!L» es el nombre de la hoja Datos");
        Igual("A5", 3.0, "«[0]!Solo»: el libro no lo tiene y solo una hoja sí");
        Igual("A6", 2.0, "«Calc!Dup» es el de Calc");
        Igual("A7", 1.0, "«Datos!Dup»: Datos no tiene Dup, es el del libro");
        Igual("A8", 99.0, "«[1]!Externo» (de otro libro) conserva lo que guardó Excel");
        Igual("A9", 3.0, "«[0]Datos!A2» es la celda de este libro");
        Igual("A10", 7.0, "«[0]!g» y «[0]!dup» sin importar mayúsculas");
        Igual("A11", true, "«[0]!Doble» de dos hojas y no del libro: #¿NOMBRE?");
        Igual("A12", 2.0, "«INDEX([0]!G,0,1)», la columna del nombre: su segundo renglón");
        var invalidas = l.Invalidas.ToList();
        Check("Nombres: la única fórmula que no se entiende es la del nombre de otro libro",
            invalidas.Count == 1 && invalidas[0].Contains("Calc!A8", StringComparison.Ordinal) && invalidas[0].Contains("otro libro", StringComparison.Ordinal),
            string.Join(" | ", invalidas));
    }

    private static void Escribir(string ruta, IReadOnlyList<(string Celda, string Formula, string Guardado)> formulas)
    {
        static string E(string s) => System.Security.SecurityElement.Escape(s);
        const string Ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        const string Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        const string Pkg = "http://schemas.openxmlformats.org/package/2006/relationships";
        var calc = new StringBuilder($"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><worksheet xmlns=\"{Ns}\"><sheetData>");

        foreach (var (celda, f, v) in formulas)
        {
            calc.Append($"<row r=\"{celda[1..]}\"><c r=\"{celda}\"><f>{E(f)}</f><v>{v}</v></c></row>");
        }

        calc.Append("</sheetData></worksheet>");
        var partes = new Dictionary<string, string>
        {
            ["[Content_Types].xml"] = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">"
                                      + "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/>"
                                      + "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>"
                                      + "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>"
                                      + "<Override PartName=\"/xl/worksheets/sheet2.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/></Types>",
            ["_rels/.rels"] = $"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"{Pkg}\">"
                              + $"<Relationship Id=\"rId1\" Type=\"{Rel}/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>",
            ["xl/workbook.xml"] = $"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><workbook xmlns=\"{Ns}\" xmlns:r=\"{Rel}\"><sheets>"
                                  + "<sheet name=\"Datos\" sheetId=\"1\" r:id=\"rId1\"/><sheet name=\"Calc\" sheetId=\"2\" r:id=\"rId2\"/></sheets><definedNames>"
                                  + "<definedName name=\"Doble\" localSheetId=\"0\">Datos!$A$1</definedName><definedName name=\"Doble\" localSheetId=\"1\">Datos!$A$2</definedName>"
                                  + "<definedName name=\"Dup\">Datos!$A$1</definedName><definedName name=\"Dup\" localSheetId=\"1\">Datos!$A$2</definedName>"
                                  + "<definedName name=\"G\">Datos!$A$1:$A$3</definedName><definedName name=\"L\" localSheetId=\"0\">Datos!$B$1</definedName>"
                                  + "<definedName name=\"Solo\" localSheetId=\"0\">Datos!$A$3</definedName></definedNames></workbook>",
            ["xl/_rels/workbook.xml.rels"] = $"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"{Pkg}\">"
                                             + $"<Relationship Id=\"rId1\" Type=\"{Rel}/worksheet\" Target=\"worksheets/sheet1.xml\"/>"
                                             + $"<Relationship Id=\"rId2\" Type=\"{Rel}/worksheet\" Target=\"worksheets/sheet2.xml\"/></Relationships>",
            ["xl/worksheets/sheet1.xml"] = $"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><worksheet xmlns=\"{Ns}\"><sheetData>"
                                           + "<row r=\"1\"><c r=\"A1\"><v>1</v></c><c r=\"B1\"><v>10</v></c></row><row r=\"2\"><c r=\"A2\"><v>2</v></c></row>"
                                           + "<row r=\"3\"><c r=\"A3\"><v>3</v></c></row></sheetData></worksheet>",
            ["xl/worksheets/sheet2.xml"] = calc.ToString(),
        };

        if (File.Exists(ruta))
        {
            File.Delete(ruta);
        }

        using var zip = ZipFile.Open(ruta, ZipArchiveMode.Create);

        foreach (var (nombre, texto) in partes)
        {
            using var s = zip.CreateEntry(nombre).Open();
            var b = new UTF8Encoding(false).GetBytes(texto);
            s.Write(b, 0, b.Length);
        }
    }

    // ------------------------------------------------------------------------------------ 2. el libro del sismo

    private const string FormulaAg3 = "_xlfn.IFS(F4=\"Concreto\",INDEX(BASEDATOS!CONCRETO,0,1),F4=\"Acero y compuestos\",INDEX([0]!ACERO,0,1),"
                                      + "F4=\"Mampostería\",INDEX([0]!MAMPOSTERÍA,0,1),F4=\"Madera y bambú\",INDEX([0]!MADERA,0,1))";

    private const string FormulaAb9 = "IF(AB6=\"A\",INDEX([0]!ACERO,0,3),INDEX(BASEDATOS!CONCRETO,0,3))";

    private static void ElDelSismo(string carpetaHojas, string salida)
    {
        var copia = Path.Combine(salida, "nombres23-sismo.xlsm");
        File.Copy(Path.Combine(carpetaHojas, LibroSismo), copia, overwrite: true);

        // Que las formulas de la plantilla sean las que se revisan aqui (si la plantilla cambia, esta prueba se revisa).
        using (var zip = ZipFile.OpenRead(copia))
        {
            var todo = string.Concat(zip.Entries.Where(e => e.FullName.StartsWith("xl/worksheets/sheet", StringComparison.Ordinal))
                .Select(e => { using var r = new StreamReader(e.Open()); return r.ReadToEnd(); }));
            Check("Sismo: la plantilla trae «INDEX([0]!ACERO,0,1)» y «BASEDATOS!CONCRETO» en ESPECTRO NTC 2023",
                todo.Contains(FormulaAg3, StringComparison.Ordinal) && todo.Contains(FormulaAb9, StringComparison.Ordinal));
        }

        var l = LibroCalculo.Abrir(copia);
        var cmp = l.CompararConExcel(400);
        // Lo que hace la app al mostrar la hoja: revisa todas las formulas (tambien las de matriz de varias celdas).
        l.EsDato(HojaNtc, 4, 6);
        _ = l.Clase(HojaNtc, 3, 33);
        _ = l.Clase(HojaNtc, 9, 28);
        Check("Sismo: CadLink calcula todo el libro (ni una fórmula sin entender: sin el aviso amarillo)", l.CalculaTodo,
            string.Join(" | ", l.NoSoportadas.Concat(l.Invalidas).Take(6)));
        Check("Sismo: ESPECTRO NTC 2023 da lo mismo que Excel", cmp.Diferentes.All(d => d.Hoja != HojaNtc),
            string.Join(" | ", cmp.Diferentes.Where(d => d.Hoja == HojaNtc).Take(5).Select(d => $"{d.Celda}: {Num(d.Excel)} → {Num(d.CadLink)}")));

        // Cada elemento de las dos formulas de matriz, calculado por CadLink en una celda vacia, contra lo que guardo Excel.
        var antes = Enumerable.Range(3, 4).Select(f => Num(l.Valor(HojaNtc, f, 33))).Concat(Enumerable.Range(9, 31).Select(f => Num(l.Valor(HojaNtc, f, 28)))).ToList();
        var malos = new List<string>();

        void Elemento(string formula, int i, int fila, int columna)
        {
            l.Escribir(HojaNtc, 900, 120, "=INDEX(" + formula + "," + i.ToString(CultureInfo.InvariantCulture) + ")", out var error);
            var v = Num(l.Valor(HojaNtc, 900, 120));
            var excel = Num(l.Valor(HojaNtc, fila, columna));

            if (v != excel || error is not null)
            {
                malos.Add($"{(columna == 33 ? "AG" : "AB")}{fila}: Excel {excel} · CadLink {v} {error}");
            }
        }

        for (var i = 1; i <= 4; i++)
        {
            Elemento(FormulaAg3, i, 2 + i, 33);
        }

        for (var i = 1; i <= 31; i++)
        {
            Elemento(FormulaAb9, i, 8 + i, 28);
        }

        Check("Sismo: AG3:AG6 (el sistema estructural con [0]!ACERO, [0]!MADERA… y BASEDATOS!CONCRETO) y AB9:AB39 (el Q) dan lo que guardó Excel",
            malos.Count == 0, string.Join(" | ", malos.Take(5)));
        Check("Sismo: AG3 es el texto que guardó Excel", Num(l.Valor(HojaNtc, 3, 33)) == "Sistema a base de tableros de madera contrachapada ductilidad Baja",
            Num(l.Valor(HojaNtc, 3, 33)));
        var despues = Enumerable.Range(3, 4).Select(f => Num(l.Valor(HojaNtc, f, 33))).Concat(Enumerable.Range(9, 31).Select(f => Num(l.Valor(HojaNtc, f, 28)))).ToList();
        Check("Sismo: las celdas de las dos matrices no cambian al revisar", antes.SequenceEqual(despues));
        Check("Sismo: la revisión sigue sin fórmulas sin entender", l.CalculaTodo, string.Join(" | ", l.Invalidas.Take(3)));
    }

    // ------------------------------------------------------------------------------------ 3. las demas plantillas

    private static void LasDemas(string carpetaHojas)
    {
        foreach (var ruta in Directory.GetFiles(carpetaHojas, "*.xlsm").Where(r => Path.GetFileName(r) != LibroSismo).OrderBy(r => r, StringComparer.Ordinal))
        {
            var l = LibroCalculo.Abrir(ruta);
            l.Recalcular();
            l.EsDato(l.Hojas[0].Nombre, 1, 1);
            Check($"Plantillas: «{Path.GetFileName(ruta)}» sigue calculando todo", l.CalculaTodo,
                string.Join(" | ", l.NoSoportadas.Concat(l.Invalidas).Take(4)));
        }
    }
}
