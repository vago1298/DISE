using System.Globalization;
using System.Text;
using CadLink.Etabs;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;
using ETABSv1;

// ============================================================================
//  EL ORDENAMIENTO DE LAS MACROS DE Rev. Muros.Mampo (ronda 10)
//
//  El usuario dio permiso («si hazlo el reordenamiento») de cambiar los ordenamientos de burbuja de las macros por uno
//  más rápido que dé el mismo orden: tools/muros_ordenamiento.py (por mezcla, estable, con la misma clave o la misma
//  comparación). Aquí se comprueba, contra una copia con las macros como venían (el mismo script con --deshacer):
//    1. que el script solo cambió xl/vbaProject.bin y, dentro, los ocho módulos (M1, M2 a M5, M6, M8, M12);
//    2. cada ordenamiento nuevo, tomado tal cual del libro, contra el de antes, con listas al azar llenas de repetidos
//       (las claves iguales son las que dirían si el orden nuevo es otro): M1 y M12 no se pueden correr completas con
//       el ETABS de prueba (cambian el modelo), así que sus bloques se corren solos con los arreglos que usan;
//    3. las macros completas con un modelo de muros con nombres que dan claves iguales («M3X» y «B3X», «AP2X» y
//       «AP02X»): las cuatro de ELEM. MECA. (M2 a M5), LONGITUD DE MUROS (M6) y los antepechos (M8), con el libro de
//       ahora y con la copia de antes, y ELEM. MECA. y LONGITUD DE MUROS iguales celda por celda.
//  Con 350 muros y 10 niveles, lo mismo (y el tiempo) lo mide «dotnet run -c Release -- fluidez mampo todo» contra una
//  copia de antes (el reporte libros10.md dice cómo).
// ============================================================================

internal static class PruebaOrdenamiento
{
    private const string Libro = "Rev. Muros.Mampo.xlsm";

    private static readonly string[] Cambiados =
    {
        "M12_AsignarAntepechos", "M1_PierLabels", "M2_ElemMeca_DIN_A", "M3_ElemMeca_DIN_B", "M4_ElemMeca_EST_A", "M5_ElemMeca_EST_B",
        "M6_LongitudMuros", "M8_ElemMeca_Antepechos",
    };

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    public static void Todo(string hojas, string salida, Action<string, bool, string> check)
    {
        _check = check;
        Console.WriteLine($"[{Libro}] el ordenamiento por mezcla de las macros (tools/muros_ordenamiento.py)");
        var plantilla = Path.Combine(hojas, Libro);
        var raiz = Path.GetFullPath(Path.Combine(hojas, "..", "..", "..", "..", ".."));
        var script = Path.Combine(raiz, "tools", "muros_ordenamiento.py");
        var comoVenia = Path.Combine(salida, "Rev. Muros.Mampo (ordenamiento de antes).xlsm");
        File.Delete(comoVenia);
        var (codigo, dijo) = PruebaMampo.Python(script, "--deshacer", plantilla, comoVenia);
        Check($"tools/muros_ordenamiento.py --deshacer hace una copia con los ordenamientos de antes ({dijo.Split('\n')[0].Trim()})", codigo == 0 && File.Exists(comoVenia), dijo);

        if (!File.Exists(comoVenia))
        {
            return;
        }

        var antes = ProyectoVba.Leer(comoVenia).Modulos.ToDictionary(m => m.Nombre, m => m.Codigo);
        var ahora = ProyectoVba.Leer(plantilla).Modulos.ToDictionary(m => m.Nombre, m => m.Codigo);
        var cambiaron = antes.Keys.Where(k => !ahora.TryGetValue(k, out var c) || c != antes[k]).OrderBy(k => k, StringComparer.Ordinal).ToList();
        var lista = string.Join(", ", Cambiados);
        Check($"el libro de Plantillas/Hojas ya tiene el ordenamiento nuevo: contra la copia cambian solo {lista}, y los otros {antes.Count - Cambiados.Length} módulos tienen su código tal cual",
            cambiaron.SequenceEqual(Cambiados) && ahora.Count == antes.Count, string.Join(", ", cambiaron));
        var partes = PruebaMampo.PartesDistintas(comoVenia, plantilla);
        Check($"y de la copia solo cambia xl/vbaProject.bin ({string.Join(", ", partes)})", partes.SequenceEqual(new[] { "xl/vbaProject.bin" }));

        // Que ninguna macro de antes siga ordenando de a dos vecinos con su clave en cada vuelta (los de los pisos se quedan).
        Check("en los ocho módulos ya no hay ordenamientos de burbuja de muros, antepechos ni tramos (solo los de los pisos por elevación)",
            Cambiados.All(m => !ahora[m].Contains("PierSortKey(pierAll(pj))", StringComparison.Ordinal) && !ahora[m].Contains("CompareCustom(allKeys(j)", StringComparison.Ordinal)
                               && !ahora[m].Contains("NatKey(spAll(j))", StringComparison.Ordinal) && !ahora[m].Contains("skA > skB", StringComparison.Ordinal)
                               && !ahora[m].Contains("If kB <= kA Then Exit Do", StringComparison.Ordinal)
                               && !ahora[m].Contains("ExtractStoryNumber(allKeys(j))", StringComparison.Ordinal)));

        // Los procedimientos nuevos son el mismo texto en todos los módulos que los llevan.
        var ordenar = Procedimiento(ahora["M1_PierLabels"], "Private Sub OrdenarIndices(");
        Check("OrdenarIndices es el mismo en M1, M2 a M5, M8 y M12 (y PermutarTextos en todos)",
            ordenar.Length > 0 && Cambiados.Where(m => m != "M6_LongitudMuros").All(m => Procedimiento(ahora[m], "Private Sub OrdenarIndices(") == ordenar)
            && Cambiados.Where(m => m != "M12_AsignarAntepechos").Select(m => Procedimiento(ahora[m], "Private Sub PermutarTextos(")).Distinct().Count() == 1);

        foreach (var (libro, m) in new[] { (plantilla, "de ahora"), (comoVenia, "de antes") })
        {
            var macros = MacrosDelLibro.Leer(libro);
            var revisadas = new[] { "NombrarPier_Consolidado", "ExportarElemMecanicosA", "ExportarElemMecanicosB", "ExportarElemMecanicosESTA", "ExportarElemMecanicosESTB",
                "Extract_WallLengths_SumByPier", "AgregarAntepechos", "AsignarSpandrel_Antepechos", MacrosDeCadLink.LeerTodoMampo };
            Check($"CadLink entiende las macros {m} y las puede correr ({revisadas.Length})",
                macros.Errores.Count == 0 && revisadas.All(r => macros.Revisar(r) is null),
                string.Join(" | ", macros.Errores.Concat(revisadas.Select(r => macros.Revisar(r)).OfType<string>())));
        }

        LosBloquesSolos(antes, ahora);
        LasMacrosCompletas(plantilla, comoVenia, salida);
    }

    // ------------------------------------------------------------------ 2. cada bloque, solo

    /// <summary>El texto de un procedimiento del modulo (de su primer renglon hasta su End Sub / End Function).</summary>
    internal static string Procedimiento(string codigo, string empieza)
    {
        var r = codigo.Split("\r\n");
        var i = Array.FindIndex(r, x => x.StartsWith(empieza, StringComparison.Ordinal));

        if (i < 0)
        {
            return string.Empty;
        }

        var fin = r[i].TrimStart().StartsWith("Private Sub", StringComparison.Ordinal) || r[i].TrimStart().StartsWith("Sub", StringComparison.Ordinal) ? "End Sub" : "End Function";
        var j = Array.FindIndex(r, i, x => x == fin);
        return string.Join("\r\n", r[i..(j + 1)]);
    }

    /// <summary>
    /// El bloque nuevo de un modulo: desde el comentario «' Por mezcla (» numero «cual» hasta el «End If» de su If (con la
    /// misma sangria que el comentario).
    /// </summary>
    private static string Bloque(string codigo, int cual = 0)
    {
        var r = codigo.Split("\r\n");
        var inicios = Enumerable.Range(0, r.Length).Where(i => r[i].TrimStart().StartsWith("' Por mezcla (", StringComparison.Ordinal)).ToList();
        var i0 = inicios[cual];
        var sangria = r[i0][..(r[i0].Length - r[i0].TrimStart().Length)];
        var j = Array.FindIndex(r, i0, x => x == sangria + "End If");
        return string.Join("\r\n", r[i0..(j + 1)]);
    }

    /// <summary>
    /// Los bloques de M1, M2 (el de M3 a M5 es el mismo texto), M8 y M12 y las dos funciones de M6, los de antes (de la
    /// copia) y los de ahora (del libro), corridos en el interprete de CadLink con listas al azar con muchos repetidos.
    /// </summary>
    private static void LosBloquesSolos(Dictionary<string, string> antes, Dictionary<string, string> ahora)
    {
        Console.WriteLine($"[{Libro}] cada ordenamiento de ahora contra el de antes, solo, con listas al azar con repetidos");
        Check("el bloque de los muros es el mismo texto en M2, M3, M4 y M5", new[] { "M3_ElemMeca_DIN_B", "M4_ElemMeca_EST_A", "M5_ElemMeca_EST_B" }
            .All(m => Bloque(ahora[m]) == Bloque(ahora["M2_ElemMeca_DIN_A"])));

        // El bloque de antes se toma de la copia: los renglones entre los que tienen igual los dos modulos.
        static string DeAntes(string viejo, string nuevo, string bloqueNuevo)
        {
            var v = viejo.Split("\r\n");
            var n = nuevo.Split("\r\n");
            var b = bloqueNuevo.Split("\r\n");
            var i = Enumerable.Range(0, n.Length - b.Length + 1).First(k => n.Skip(k).Take(b.Length).SequenceEqual(b));
            var previos = n[Math.Max(0, i - 8)..i];
            var despues = n.Skip(i + b.Length).Take(8).ToArray();
            var desde = Enumerable.Range(0, v.Length).First(k => v.Skip(k).Take(previos.Length).SequenceEqual(previos)) + previos.Length;
            var j = Enumerable.Range(desde, v.Length - desde).First(k => v.Skip(k).Take(despues.Length).SequenceEqual(despues));
            return string.Join("\r\n", v[desde..j]);
        }

        var m1 = ahora["M1_PierLabels"];
        var m2 = ahora["M2_ElemMeca_DIN_A"];
        var m6 = ahora["M6_LongitudMuros"];
        var m8 = ahora["M8_ElemMeca_Antepechos"];
        var m12 = ahora["M12_AsignarAntepechos"];
        var codigo = new StringBuilder();
        codigo.Append("""
            Option Explicit
            Private s As Double

            Private Function Azar(ByVal m As Long) As Long
                s = s * 69069# + 1#
                s = s - Int(s / 4294967296#) * 4294967296#
                Azar = Int(s / 4294967296# * m)
            End Function

            Private Function Texto(v() As String, ByVal n As Long) As String
                Dim k As Long, t As String
                For k = 0 To n - 1
                    t = t & v(k) & ";"
                Next k
                Texto = t
            End Function

            Private Function Numeros(v() As Double, ByVal n As Long) As String
                Dim k As Long, t As String
                For k = 0 To n - 1
                    t = t & CStr(v(k)) & ";"
                Next k
                Numeros = t
            End Function

            Private Function Indices(v() As Long, ByVal n As Long) As String
                Dim k As Long, t As String
                For k = 0 To n - 1
                    t = t & CStr(v(k)) & ";"
                Next k
                Indices = t
            End Function

            """.Replace("\n", "\r\n"));

        // Los procedimientos que usan los bloques, tomados del libro (los de antes y los de ahora son el mismo texto).
        foreach (var (m, p) in new[] { (m2, "Private Function PierSortKey("), (m8, "Private Function NatKey("), (m12, "Private Function ClaveG("),
                     (m1, "Private Sub OrdenarIndices("), (m1, "Private Sub PermutarTextos("), (m1, "Private Sub PermutarNumeros(") })
        {
            codigo.Append(Procedimiento(m, p)).Append("\r\n\r\n");
        }

        // M2 a M5: los nombres de los muros («M3X», «B3X», «M12Y», «MURO»...), con su clave PierSortKey.
        string Muros(string bloque, string nombre) => $$"""
            Public Function {{nombre}}(ByVal semilla As Double, ByVal nPiers As Long) As String
                Dim pierAll() As String, i As Long
                Dim pi As Long, pj As Long, tmpPier As String
                s = semilla
                ReDim pierAll(0 To nPiers - 1)
                For i = 0 To nPiers - 1
                    pierAll(i) = Choose(Azar(4) + 1, "M", "B", "MURO", "A") & IIf(Azar(5) = 0, "", CStr(Azar(12))) & Choose(Azar(3) + 1, "X", "Y", "") & IIf(Azar(9) = 0, "-" & i, "")
                Next i
            {{bloque}}
                {{nombre}} = Texto(pierAll, nPiers)
            End Function

            """;
        codigo.Append(Muros(DeAntes(antes["M2_ElemMeca_DIN_A"], m2, Bloque(m2)), "MurosAntes")).Append(Muros(Bloque(m2), "MurosAhora"));

        // M8: los antepechos («AP2X», «AP02X», «ap2x »...), con su clave NatKey.
        string Antepechos(string bloque, string nombre) => $$"""
            Public Function {{nombre}}(ByVal semilla As Double, ByVal nSp As Long) As String
                Dim spAll() As String, i As Long, j As Long, tN As String
                s = semilla
                ReDim spAll(0 To nSp - 1)
                For i = 0 To nSp - 1
                    spAll(i) = Choose(Azar(3) + 1, "AP", "ap", " AP") & Choose(Azar(3) + 1, "", "0", "00") & CStr(Azar(10)) & Choose(Azar(3) + 1, "X", "Y", "x ") & IIf(Azar(4) = 0, "B" & Azar(3), "")
                Next i
            {{bloque}}
                {{nombre}} = Texto(spAll, nSp)
            End Function

            """;
        codigo.Append(Antepechos(DeAntes(antes["M8_ElemMeca_Antepechos"], m8, Bloque(m8)), "AntepechosAntes")).Append(Antepechos(Bloque(m8), "AntepechosAhora"));

        // M1: los grupos de un nivel (eje, posicion del eje e inicio con repetidos; fin, areas y seccion los siguen).
        string Grupos(string bloque, string nombre) => $$"""
            Public Function {{nombre}}(ByVal semilla As Double, ByVal nValid As Long) As String
                Dim gEje() As String, gAxis() As Double, gStart() As Double, gEnd() As Double, gAreas() As String, gProp() As String
                Dim vi As Long, vj As Long
                Dim tmpEje As String, tmpAxis As Double, tmpStart As Double
                Dim tmpEnd As Double, tmpAr As String, tmpProp As String
                Dim skA As String, skB As String
                s = semilla
                ReDim gEje(0 To 400): ReDim gAxis(0 To 400): ReDim gStart(0 To 400): ReDim gEnd(0 To 400): ReDim gAreas(0 To 400): ReDim gProp(0 To 400)
                For vi = 0 To nValid - 1
                    gEje(vi) = IIf(Azar(2) = 0, "X", "Y")
                    gAxis(vi) = Azar(4) * 250.5 - 300
                    gStart(vi) = Azar(3) * 99.25
                    gEnd(vi) = gStart(vi) + Azar(500)
                    gAreas(vi) = "A" & vi
                    gProp(vi) = "P" & Azar(3)
                Next vi
            {{bloque}}
                {{nombre}} = Texto(gEje, nValid) & "|" & Numeros(gAxis, nValid) & "|" & Numeros(gStart, nValid) & "|" & Numeros(gEnd, nValid) & "|" & Texto(gAreas, nValid) & "|" & Texto(gProp, nValid)
            End Function

            """;
        codigo.Append(Grupos(DeAntes(antes["M1_PierLabels"], m1, Bloque(m1)), "GruposAntes")).Append(Grupos(Bloque(m1), "GruposAhora"));

        // M12: los tramos (story, eje, posicion e inicio con repetidos) y las ubicaciones.
        string Tramos(string bloque1, string bloque2, string nombre) => $$"""
            Public Function {{nombre}}(ByVal semilla As Double, ByVal nG As Long) As String
                Dim gS() As Long, gEje() As String, gAx() As Double, gSt() As Double
                Dim lEje() As String, lAx() As Double, lSt() As Double, nL As Long, lo() As Long
                Dim ord() As Long, kA As String, kB As String, tL As Long, i As Long, j As Long
                s = semilla
                ReDim gS(0 To nG - 1): ReDim gEje(0 To nG - 1): ReDim gAx(0 To nG - 1): ReDim gSt(0 To nG - 1)
                For i = 0 To nG - 1
                    gS(i) = Azar(3): gEje(i) = IIf(Azar(2) = 0, "X", "Y"): gAx(i) = Azar(3) * 120.5: gSt(i) = Azar(3) * 33.3
                Next i
                ReDim ord(0 To nG - 1)
                For i = 0 To nG - 1: ord(i) = i: Next i
            {{bloque1}}
                nL = nG
                ReDim lEje(0 To nL - 1): ReDim lAx(0 To nL - 1): ReDim lSt(0 To nL - 1)
                For i = 0 To nL - 1
                    lEje(i) = gEje(nL - 1 - i): lAx(i) = gAx(i): lSt(i) = gSt(nL - 1 - i)
                Next i
                ReDim lo(0 To nL - 1)
                For i = 0 To nL - 1: lo(i) = i: Next i
            {{bloque2}}
                {{nombre}} = Indices(ord, nG) & "|" & Indices(lo, nL)
            End Function

            """;
        codigo.Append(Tramos(DeAntes(antes["M12_AsignarAntepechos"], m12, Bloque(m12, 0)), DeAntes(antes["M12_AsignarAntepechos"], m12, Bloque(m12, 1)), "TramosAntes"))
            .Append(Tramos(Bloque(m12, 0), Bloque(m12, 1), "TramosAhora"));

        // M6: las dos funciones enteras (de antes con otro nombre), con CompareCustom, ExtractPierComponents y ExtractStoryNumber del libro.
        var m6Antes = antes["M6_LongitudMuros"];
        var funciones = new StringBuilder();

        foreach (var p in new[] { "Function SortStoryNames(", "Function SortPierNames(" })
        {
            funciones.Append(Procedimiento(m6Antes, p).Replace("SortStoryNames", "SortStoryNamesAntes").Replace("SortPierNames", "SortPierNamesAntes")).Append("\r\n\r\n");
            funciones.Append(Procedimiento(m6, p)).Append("\r\n\r\n");
        }

        foreach (var p in new[] { "Function ExtractStoryNumber(", "Function CompareCustom(", "Sub ExtractPierComponents(", "Private Sub OrdenarIndicesNum(",
                     "Private Sub OrdenarIndicesComparando(", "Private Sub PermutarTextos(" })
        {
            funciones.Append(Procedimiento(m6, p)).Append("\r\n\r\n");
        }

        funciones.Append("""
            Public Function Nombres6(ByVal semilla As Double, ByVal n As Long, ByVal deStories As Boolean, ByVal deAntes As Boolean) As String
                Dim d As Object, i As Long, r() As String, nom As String
                s = semilla
                Set d = CreateObject("Scripting.Dictionary")
                For i = 0 To n - 1
                    ' Distintos por unas letras que no cuentan para la clave (ni para CompareCustom, que no ve el prefijo).
                    If deStories Then
                        nom = Choose(Azar(4) + 1, "Story", "N", "PB", "Nivel ") & IIf(Azar(4) = 0, "", CStr(Azar(6))) & "_" & Chr(65 + i Mod 26) & Chr(65 + i \ 26)
                    Else
                        nom = Chr(65 + i Mod 26) & Chr(65 + i \ 26) & IIf(Azar(6) = 0, "", CStr(Azar(8))) & Choose(Azar(4) + 1, "X", "Y", "", "XA")
                    End If
                    d.Add nom, i
                Next i
                If deStories Then
                    If deAntes Then r = SortStoryNamesAntes(d) Else r = SortStoryNames(d)
                Else
                    If deAntes Then r = SortPierNamesAntes(d) Else r = SortPierNames(d)
                End If
                Nombres6 = Texto(r, UBound(r) + 1)
            End Function
            """.Replace("\n", "\r\n"));

        var modulos = new[]
        {
            Analizador.Leer("PruebaOrden", codigo.ToString(), false),
            Analizador.Leer("PruebaOrden6", "Option Explicit\r\nPrivate s As Double\r\n\r\n" +
                Procedimiento(codigo.ToString(), "Private Function Azar(") + "\r\n\r\n" + Procedimiento(codigo.ToString(), "Private Function Texto(") + "\r\n\r\n" + funciones, false),
        };
        var it = new Interprete(modulos, new Anfitrion());
        var casos = new[] { 1, 2, 3, 5, 8, 13, 31, 64, 100, 177 };
        var distintos = new Dictionary<string, List<string>>();
        var repetidos = new Dictionary<string, int>();

        void Comparar(string que, Func<int, double, (string Antes, string Ahora)> correr)
        {
            var mal = distintos[que] = new List<string>();

            foreach (var n in casos)
            {
                for (var k = 0; k < 6; k++)
                {
                    var semilla = (n * 7919) + (k * 104_729) + 17.0;
                    var (a, b) = correr(n, semilla);

                    if (a != b)
                    {
                        mal.Add($"n={n}, semilla {semilla}: antes «{(a.Length > 120 ? a[..120] : a)}» ahora «{(b.Length > 120 ? b[..120] : b)}»");
                    }
                }
            }
        }

        string C(string f, params object[] a) => Convert.ToString(it.Correr("PruebaOrden." + f, a), CultureInfo.InvariantCulture) ?? string.Empty;
        string C6(string f, params object[] a) => Convert.ToString(it.Correr("PruebaOrden6." + f, a), CultureInfo.InvariantCulture) ?? string.Empty;
        Comparar("muros (M2 a M5, PierSortKey)", (n, s) => (C("MurosAntes", s, n), C("MurosAhora", s, n)));
        Comparar("antepechos (M8, NatKey)", (n, s) => (C("AntepechosAntes", s, n), C("AntepechosAhora", s, n)));
        Comparar("grupos de un nivel (M1, los seis arreglos)", (n, s) => (C("GruposAntes", s, n), C("GruposAhora", s, n)));
        Comparar("tramos y ubicaciones (M12, ClaveG)", (n, s) => (C("TramosAntes", s, n), C("TramosAhora", s, n)));
        Comparar("stories (M6, SortStoryNames)", (n, s) => (C6("Nombres6", s, n, true, true), C6("Nombres6", s, n, true, false)));
        Comparar("muros por piso (M6, SortPierNames con CompareCustom)", (n, s) => (C6("Nombres6", s, n, false, true), C6("Nombres6", s, n, false, false)));

        // Que las listas de verdad traigan claves repetidas (si no, cualquier ordenamiento daria lo mismo).
        var muestra = C("MurosAhora", 17.0, 100).Split(';', StringSplitOptions.RemoveEmptyEntries);
        var claves = muestra.Select(x => Convert.ToString(it.Correr("PruebaOrden.PierSortKey", x), CultureInfo.InvariantCulture)).ToList();
        repetidos["muros"] = claves.Count - claves.Distinct().Count();

        foreach (var (que, mal) in distintos)
        {
            Check($"{que}: el orden de ahora es el de antes en {casos.Length * 6} listas de 1 a 177 elementos al azar", mal.Count == 0, string.Join(" · ", mal.Take(3)));
        }

        Check($"y las listas traen claves repetidas (en 100 muros, {repetidos["muros"]} claves PierSortKey repetidas): ahí es donde un ordenamiento que no fuera estable cambiaría el orden",
            repetidos["muros"] > 30);
    }

    // ------------------------------------------------------------------ 3. las macros completas

    private static readonly (string Piso, double Elevacion, double Altura)[] Pisos4 = { ("PB", 3.0, 3.0), ("N1", 5.8, 2.8), ("N2", 8.6, 2.8), ("N3", 11.4, 2.8) };

    private static readonly string[] Combos =
    {
        "1.5 CM + 1.7 CVMAX", "1.5 CARGA MAX", "1.3 CM + 1.5 CVMAX", "1.4 CARGA MAX", "ENVOL X DIN", "ENVOL Y DIN", "ENVOL X", "ENVOL Y", "CM + CVINST",
    };

    /// <summary>
    /// 40 muros en 4 pisos, con nombres que dan claves iguales (PierSortKey y CompareCustom: «M3X» y «B3X», «M7Y» y «MB7Y»), y seis
    /// antepechos con claves NatKey iguales («AP2X» y «AP02X»), con fuerzas de todas las combinaciones de las cuatro macros.
    /// </summary>
    private static List<string> Modelo()
    {
        Simulador.Reiniciar();
        ModeloFalsoDeFuerzas.Reiniciar();
        ModeloFalsoDeMuros.Reiniciar();
        ModeloFalsoDeDerivas.Reiniciar();
        Simulador.Bloqueado = true;
        Simulador.Unidades = eUnits.Ton_m_C;
        Simulador.Pisos.AddRange(Pisos4);
        ModeloFalsoDeMuros.Secciones.Add(new ModeloFalsoDeMuros.SeccionDeArea("MAMPO15", true, 15, "MAMPOSTERIA", "TABIQUE"));
        ModeloFalsoDeMuros.Secciones.Add(new ModeloFalsoDeMuros.SeccionDeArea("MURO20", true, 20, "CONC250", "CONCRETO"));
        ModeloFalsoDeMuros.Materiales.Add(new ModeloFalsoDeMuros.Material("CONC250", eMatType.Concrete, 250));
        ModeloFalsoDeMuros.Materiales.Add(new ModeloFalsoDeMuros.Material("MAMPOSTERIA", eMatType.Masonry));

        foreach (var c in Combos)
        {
            ModeloFalsoDeFuerzas.Combinaciones.Add((c, 0, new List<(eCNameType, string, double)>()));
        }

        var nombres = new List<string>();
        var n = 0;

        for (var j = 0; j < 40; j++)
        {
            var enX = j % 2 == 0;
            var num = (j / 2 % 7) + 1;
            var nombre = (j % 6) switch { 0 or 1 => "M", 2 or 3 => "B", 4 => "MB", _ => "A" } + num.ToString(CultureInfo.InvariantCulture) + (enX ? "X" : "Y");

            if (nombres.Contains(nombre))
            {
                nombre = "C" + nombre + j.ToString(CultureInfo.InvariantCulture);
            }

            nombres.Add(nombre);
            var largo = 200 + (35 * (j % 5));
            var (x0, y0) = enX ? (450.0 * (j % 6), 400.0 * (j / 6)) : (400.0 * (j / 6), 450.0 * (j % 6));
            var (x1, y1) = enX ? (x0 + largo, y0) : (x0, y0 + largo);
            var seccion = j % 9 == 4 ? "MURO20" : "MAMPO15";

            for (var s = 0; s < Pisos4.Length; s++)
            {
                n++;
                var (zb, zt) = (100 * (Pisos4[s].Elevacion - Pisos4[s].Altura), 100 * Pisos4[s].Elevacion);
                ModeloFalsoDeFuerzas.Piers.Add(new ModeloFalsoDeFuerzas.Pier(nombre, Pisos4[s].Piso, enX ? 0 : 90, largo, seccion == "MURO20" ? 20 : 15, (x0 + x1) / 2, (y0 + y1) / 2,
                    zb, zt, seccion == "MURO20" ? "CONC250" : "MAMPOSTERIA"));
                var pt = new[] { $"P{n}a", $"P{n}b", $"P{n}c", $"P{n}d" };
                ModeloFalsoDeFuerzas.Puntos[pt[0]] = (x0, y0, zb);
                ModeloFalsoDeFuerzas.Puntos[pt[1]] = (x1, y1, zb);
                ModeloFalsoDeFuerzas.Puntos[pt[2]] = (x1, y1, zt);
                ModeloFalsoDeFuerzas.Puntos[pt[3]] = (x0, y0, zt);
                ModeloFalsoDeMuros.Pano($"W{n}", $"W{n}", Pisos4[s].Piso, seccion, nombre, "None", pt);
                var g = (5_000.0 + (2_500.0 * (Pisos4.Length - s))) * (1 + (0.07 * (j % 5)));

                foreach (var (lugar, f) in new[] { ("Top", 0.9), ("Bottom", 1.0) })
                {
                    for (var c = 0; c < Combos.Length; c++)
                    {
                        var k = 1 + (0.11 * c);
                        ModeloFalsoDeFuerzas.FuerzasDePiers.Add(new(Pisos4[s].Piso, nombre, Combos[c], lugar, -f * g * k, f * 0.05 * g * k * (c % 2 == 0 ? 1 : -1), 0.01 * g, 0,
                            0.5 * g, f * 9 * g * k));
                    }
                }
            }
        }

        // Los antepechos: paños de planta baja y de N1 con su spandrel, sin pier.
        var aps = new[] { ("AP2X", "PB", true), ("AP02X", "PB", true), ("AP10X", "N1", true), ("AP1Y", "PB", false), ("AP01Y", "N1", false), ("AP3X", "N1", true) };

        for (var a = 0; a < aps.Length; a++)
        {
            var (sp, piso, enX) = aps[a];
            var s = Array.FindIndex(Pisos4, p => p.Piso == piso);
            var zb = 100 * (Pisos4[s].Elevacion - Pisos4[s].Altura);
            var (x0, y0) = (3_000.0 + (300 * a), 3_000.0 + (250 * a));
            var (x1, y1) = enX ? (x0 + 120, y0) : (x0, y0 + 120);
            var pt = new[] { $"AP{a}a", $"AP{a}b", $"AP{a}c", $"AP{a}d" };
            ModeloFalsoDeFuerzas.Puntos[pt[0]] = (x0, y0, zb);
            ModeloFalsoDeFuerzas.Puntos[pt[1]] = (x1, y1, zb);
            ModeloFalsoDeFuerzas.Puntos[pt[2]] = (x1, y1, zb + 100);
            ModeloFalsoDeFuerzas.Puntos[pt[3]] = (x0, y0, zb + 100);
            ModeloFalsoDeMuros.Pano($"WAP{a}", $"WAP{a}", piso, "MAMPO15", "None", sp, pt);

            foreach (var c in Combos)
            {
                var k = 1 + (0.2 * a);
                ModeloFalsoDeFuerzas.FuerzasDeSpandrels.Add(new ModeloFalsoDeFuerzas.RenglonDePier(piso, sp, c, "Left", -500 * k, 800 * k, 0, 0, 0, 40_000 * k));
                ModeloFalsoDeFuerzas.FuerzasDeSpandrels.Add(new ModeloFalsoDeFuerzas.RenglonDePier(piso, sp, c, "Right", -450 * k, -820 * k, 0, 0, 0, -38_000 * k));
            }
        }

        return nombres;
    }

    /// <summary>Las macros de ELEM. MECA., LONGITUD DE MUROS y los antepechos con el libro de ahora y con la copia de antes.</summary>
    private static void LasMacrosCompletas(string plantilla, string comoVenia, string salida)
    {
        Console.WriteLine($"[{Libro}] las macros completas con 40 muros y 6 antepechos con claves repetidas: el libro de ahora y la copia de antes, celda por celda");
        var corridas = new (string Nombre, string[] Macros)[]
        {
            ("DIN A", new[] { "ExportarElemMecanicosA", "AgregarAntepechos" }),
            ("DIN B", new[] { "ExportarElemMecanicosB", "AgregarAntepechos" }),
            ("EST A", new[] { "ExportarElemMecanicosESTA", "AgregarAntepechos" }),
            ("EST B", new[] { "ExportarElemMecanicosESTB", "AgregarAntepechos" }),
            ("LONGITUD", new[] { "Extract_WallLengths_SumByPier" }),
        };

        var nombres = Modelo().Concat(new[] { "AP2X", "AP02X", "AP10X", "AP1Y", "AP01Y", "AP3X" }).ToHashSet();

        foreach (var (nombre, lista) in corridas)
        {
            var (a, dijoA) = Correr(comoVenia, lista, salida, "antes");
            var (b, dijoB) = Correr(plantilla, lista, salida, "ahora");
            var distintas = a.Keys.Union(b.Keys).Where(k => a.GetValueOrDefault(k) != b.GetValueOrDefault(k)).Take(5).ToList();
            var muros = b.Count(kv => nombres.Contains(kv.Value));
            Check($"{nombre} ({string.Join(" + ", lista)}): ELEM. MECA. y LONGITUD DE MUROS iguales celda por celda con el libro de ahora y la copia de antes " +
                  $"({b.Count} celdas con algo, {muros} nombres de muro o antepecho)",
                a.Count > 100 && distintas.Count == 0 && dijoA == dijoB && muros > 20,
                string.Join(" · ", distintas.Select(k => $"{k}: «{a.GetValueOrDefault(k)}» / «{b.GetValueOrDefault(k)}»")) + $" · antes: {dijoA} · ahora: {dijoB}");
        }

        Simulador.Reiniciar();
        ModeloFalsoDeFuerzas.Reiniciar();
        ModeloFalsoDeMuros.Reiniciar();
        ModeloFalsoDeDerivas.Reiniciar();
    }

    private static (Dictionary<string, string> Celdas, string Dijo) Correr(string libro, string[] lista, string salida, string cual)
    {
        Modelo();
        var copia = Path.Combine(salida, $"orden-{cual}.xlsm");
        File.Copy(libro, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var macros = MacrosDelLibro.Leer(copia);
        var host = new Anfitrion();
        var estados = new List<string>();

        foreach (var m in lista)
        {
            var r = macros.Correr(m, calc, fmt, copia, host, "PANEL");
            estados.Add($"{m} {r.Estado}{(r.Estado == EstadoMacro.Terminada ? string.Empty : " " + r.Mensaje + " en " + r.Donde)}");
        }

        var res = new Dictionary<string, string>();

        foreach (var hoja in new[] { "ELEM. MECA.", "LONGITUD DE MUROS" })
        {
            foreach (var ((f, c), v) in calc.Valores(hoja, new RangoCeldas(1, 1, 1_000, 60)))
            {
                var t = v is double d ? d.ToString("R", CultureInfo.InvariantCulture) : Convert.ToString(v, CultureInfo.InvariantCulture) ?? string.Empty;

                // La fecha y la hora que escriben las macros en el encabezado.
                t = System.Text.RegularExpressions.Regex.Replace(t, @"\d{2}/\d{2}/\d{4} \d{2}:\d{2}", "(fecha)");

                if (t.Length > 0)
                {
                    res[$"{hoja}!{LibroConFormato.NombreColumna(c)}{f}"] = t;
                }
            }
        }

        var cuadros = System.Text.RegularExpressions.Regex.Replace(string.Join(" | ", host.Mensajes), @"\d{2}/\d{2}/\d{4} \d{2}:\d{2}", "(fecha)");
        return (res, string.Join("; ", estados) + " · " + cuadros.Replace("\r\n", " / "));
    }
}
