using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using CadLink.Etabs;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;
using ETABSv1;

// ============================================================================
//  LAS MACROS DE ETABS DEL LIBRO Rev. Muros.Mampo, CORRIDAS POR CADLINK CONTRA EL ETABS DE PRUEBA, Y SU
//  BOTON DE CADLINK «LEER TODO DE ETABS»
//
//  1. Las macros del libro, sin tocarlas, en el interprete de CadLink. Un modelo de dos pisos (PB y N1) con
//     un muro de mamposteria en X (M1X, 4 m) y uno de concreto en Y (M1Y, 3 m), con las secciones marcadas
//     en sus notas como las marca el libro («MURO DE MAMPOSTERIA», «CONCRETO»):
//       - «Actualizar_LongitudMuros» (boton 2 del PANEL): longitud y altura de cada pier por piso en la
//         hoja LONGITUD DE MUROS;
//       - «Actualizar_DIN_B» (boton 3, grupo B, analisis dinamico): P, V2 y M3 criticos (el maximo
//         absoluto, arriba y abajo, de las cuatro combinaciones del grupo B), material y espesor en ELEM.
//         MECA.; luego los antepechos (no hay) y «actualizar filas».
//     Lo esperado se calcula aqui de las fuerzas del modelo. Una combinacion del grupo A con fuerzas diez
//     veces mayores no debe usarse, y ETABS tiene que quedar en las unidades del usuario.
//  2. Los cuadros juntados (Interprete.Juntar): un modulo de CadLink que lo pide recoge los cuadros de las
//     macros del libro que llama; las preguntas salen; lo que no recoge sale al final.
//  3. Una conexion por corrida (ObjetosCsi): tres macros, una conexion, y las unidades de vuelta una vez.
//  4. El boton «LEER TODO DE ETABS» (CadLinkMampo.bas) con un modelo de tres pisos (dos muros de
//     mamposteria en X, uno de concreto en Y y un antepecho), con las combinaciones de cada caso: deja
//     ELEM. MECA., LONGITUD DE MUROS, ENTREPISO, las hojas por nivel y RESUMEN como si se hubieran pulsado
//     los botones 2, 3, 7 y 4 uno por uno, con una sola conexion y un solo cuadro; pregunta solo si el
//     modelo tiene las combinaciones de los dos grupos (o de los dos analisis); y lo demas.
//  5. El grupo A y el B (ronda 6: «Es 1.5 CARGA MAX para grupo A y 1.4 CARGA MAX para grupo B»): el grupo que decide el boton
//     con modelos de cada grupo, de los dos y con solo una de sus combinaciones. El libro ya viene corregido (ronda 7, «sí haz
//     el cambio»: tools/muros_grupo_a.py): sus macros del grupo A leen «1.5 CARGA MAX» en CadLink y el aviso no sale. El aviso
//     del grupo A queda para las copias de antes que ya estaban en una memoria: se prueba con una copia con las macros como
//     venían (tools/muros_grupo_a.py --deshacer), que difiere del libro solo en esos tres renglones.
// ============================================================================

internal static class PruebaMampo
{
    private const string Libro = "Rev. Muros.Mampo.xlsm";

    // Las cuatro combinaciones de ExportarElemMecanicosB (grupo B), la de servicio de DATOS E53 y una del grupo A.
    private static readonly string[] GrupoB = { "1.3 CM + 1.5 CVMAX", "1.4 CARGA MAX", "ENVOL X DIN", "ENVOL Y DIN" };
    private const string Servicio = "CM + CVINST";
    private const string GrupoA = "1.5 CM + 1.7 CVMAX";

    // Los pisos (m) y los muros: pier, de abajo arriba sus pisos, extremos en planta (cm), sección.
    private static readonly (string Piso, double Elevacion, double Altura)[] Pisos = { ("PB", 3.0, 3.0), ("N1", 5.8, 2.8) };

    private static readonly (string Pier, double X0, double Y0, double X1, double Y1, string Seccion, string Notas, double Espesor)[] Muros =
    {
        ("M1X", 0, 0, 400, 0, "MAMPO15", "MURO DE MAMPOSTERIA", 15),
        ("M1Y", 0, 0, 0, 300, "MURO20", "CONCRETO", 20),
    };

    // Las macros del PANEL que van a ETABS, las de filas y las que llaman. Capturas_a_Word y Diagrama_PM_Todos no corren en
    // CadLink (Word y gráficas de Excel): se comprueba aparte que lo dice.
    private static readonly string[] DeEtabs =
    {
        "NombrarPier_Consolidado", "Actualizar_LongitudMuros", "Extract_WallLengths_SumByPier", "Actualizar_DIN_A", "Actualizar_DIN_B",
        "Actualizar_EST_A", "Actualizar_EST_B", "ExportarElemMecanicosA", "ExportarElemMecanicosB", "ExportarElemMecanicosESTA",
        "ExportarElemMecanicosESTB", "Actualizar_Antepechos", "AsignarSpandrel_Antepechos", "Distorsiones_ETABS", "ActualizarFilasMuros",
        "MostrarNiveles",
    };

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    public static void Todo(string hojas, string salida, Action<string, bool, string> comprobar)
    {
        _check = comprobar;
        LasMacrosDelLibro(hojas, salida);
        LosCuadrosJuntados();
        LaConexionDeLaCorrida();
        ElBoton(hojas, salida);
        LosGrupos(hojas, salida);
    }

    /// <summary>
    /// Una parte nada mas (con toda la sección junta la máquina se queda sin memoria): 1 = las macros del libro, 2 = los
    /// cuadros juntados, la conexión de la corrida y el botón «LEER TODO DE ETABS», 3 = los grupos A y B.
    /// </summary>
    public static void Parte(int parte, string hojas, string salida, Action<string, bool, string> comprobar)
    {
        _check = comprobar;

        switch (parte)
        {
            case 1:
                LasMacrosDelLibro(hojas, salida);
                break;
            case 2:
                LosCuadrosJuntados();
                LaConexionDeLaCorrida();
                ElBoton(hojas, salida);
                break;
            default:
                LosGrupos(hojas, salida);
                break;
        }
    }

    private static void LasMacrosDelLibro(string hojas, string salida)
    {
        Console.WriteLine($"[{Libro}] las macros de ETABS del libro, en CadLink");
        var copia = Path.Combine(salida, Libro);
        File.Copy(Path.Combine(hojas, Libro), copia, overwrite: true);
        var macros = MacrosDelLibro.Leer(copia);
        var noCorren = DeEtabs.Where(m => macros.Revisar(m) is not null).Select(m => $"{m}: {macros.Revisar(m)}").ToList();
        Check($"MacrosDelLibro.Revisar: CadLink corre completas las {DeEtabs.Length} macros del PANEL (las de ETABS y las de filas) y las que llaman", noCorren.Count == 0, string.Join(" | ", noCorren));
        // Ronda 8: ningún botón va a Excel; las capturas a Word y las gráficas P-M también las hace CadLink (SinExcel.cs).
        Check("y también «Capturas_a_Word» (Word) y «Diagrama_PM_Todos» (gráficas), que antes iban a Excel",
            macros.Revisar("Capturas_a_Word") is null && macros.Revisar("Diagrama_PM_Todos") is null,
            $"{macros.Revisar("Capturas_a_Word")} / {macros.Revisar("Diagrama_PM_Todos")}");

        // ---- botón 2: longitud de muros
        Modelo();
        var calc = LibroCalculo.Abrir(copia);
        var fmt = LibroConFormato.Abrir(copia);
        var host = new Anfitrion();
        var r = macros.Correr("Actualizar_LongitudMuros", calc, fmt, copia, host, "PANEL");
        Check($"«Actualizar_LongitudMuros» terminó ({r.Estado}, {r.Pasos} instrucciones, {r.Tiempo.TotalSeconds:0.00} s)", r.Estado == EstadoMacro.Terminada,
            $"{r.Mensaje} en {r.Donde}");
        Check("dijo lo mismo que en Excel: «Proceso completado. Muros X en filas 2-201 | Muros Y en filas 204+»",
            host.Mensajes.FirstOrDefault() == "Proceso completado. Muros X en filas 2-201 | Muros Y en filas 204+", string.Join(" | ", host.Mensajes));

        const string Lon = "LONGITUD DE MUROS";
        string V(string hoja, int fila, int col) => calc.Valor(hoja, fila, col) is { } v ? Convert.ToString(v, CultureInfo.InvariantCulture) ?? string.Empty : "(vacía)";
        var x = $"{V(Lon, 2, 1)} {V(Lon, 2, 2)} × {V(Lon, 2, 3)} / {V(Lon, 2, 5)} {V(Lon, 2, 6)} × {V(Lon, 2, 7)}";
        Check($"LONGITUD DE MUROS, muros en X (fila 2, PB / N1): {x}", x == "M1X 4 × 3 / M1X 4 × 2.8");
        var y = $"{V(Lon, 204, 1)} {V(Lon, 204, 2)} × {V(Lon, 204, 3)} / {V(Lon, 204, 5)} {V(Lon, 204, 6)} × {V(Lon, 204, 7)}";
        Check($"y en Y (fila 204): {y}", y == "M1Y 3 × 3 / M1Y 3 × 2.8");
        Check("ETABS quedó en las unidades del usuario (t, m)", Simulador.Unidades == eUnits.Ton_m_C, Simulador.Unidades.ToString());

        // ---- botón 3, grupo B, dinámico
        Modelo();
        host = new Anfitrion();
        r = macros.Correr("Actualizar_DIN_B", calc, fmt, copia, host, "PANEL");
        Check($"«Actualizar_DIN_B» terminó ({r.Estado}, {r.Pasos} instrucciones, {r.Tiempo.TotalSeconds:0.00} s)", r.Estado == EstadoMacro.Terminada,
            $"{r.Mensaje} en {r.Donde}");
        var aviso = host.Mensajes.FirstOrDefault() ?? string.Empty;
        Check("«Exportacion completada» con 2 pisos sin la base, 1 muro en X, 1 en Y y las 4 combinaciones del grupo B",
            aviso.StartsWith("Exportacion completada.", StringComparison.Ordinal) && aviso.Contains("2 (sin BASE)") && aviso.Contains("Muros X       :  1")
            && aviso.Contains("Muros Y       :  1") && aviso.Contains("4 de 4"), aviso);
        Check("sin errores (los antepechos, que no hay, en silencio)", !host.Mensajes.Any(m => m.Contains("Error", StringComparison.OrdinalIgnoreCase)), string.Join(" | ", host.Mensajes));
        Check("y «actualizar filas» cuenta un muro en X y uno en Y en PB y en 1N",
            host.Mensajes.LastOrDefault() is { } f && f.Contains("PB:  X = 1   Y = 1") && f.Contains("1N:  X = 1   Y = 1"), host.Mensajes.LastOrDefault() ?? string.Empty);

        const string Em = "ELEM. MECA.";
        Check("el encabezado de ELEM. MECA. dice GRUPO B (DATOS E16 saca de ahí el factor de carga 1.3)", V(Em, 1, 2).Contains("GRUPO B"), V(Em, 1, 2));

        for (var s = 0; s < Pisos.Length; s++)
        {
            foreach (var (m, fila) in new[] { (Muros[0], 6), (Muros[1], 207) })
            {
                var c = 2 + (10 * s);
                var e = Esperado(m.Pier, Pisos[s].Piso);
                var hoja = string.Join(" · ", Enumerable.Range(0, 9).Select(k => V(Em, fila, c + k)));
                var debe = string.Join(" · ", new[] { m.Pier, e.CP, F(e.P), e.CV, F(e.V2), e.CM, F(e.M3), m.Notas, F(m.Espesor) });
                Check($"ELEM. MECA. {m.Pier} en {Pisos[s].Piso}: {hoja}", hoja == debe, "se esperaba " + debe);
            }
        }

        Check("ETABS quedó en las unidades del usuario (t, m)", Simulador.Unidades == eUnits.Ton_m_C, Simulador.Unidades.ToString());
    }

    private static string F(double v) => v.ToString("R", CultureInfo.InvariantCulture);

    private static void Modelo()
    {
        Simulador.Reiniciar();
        ModeloFalsoDeFuerzas.Reiniciar();
        ModeloFalsoDeMuros.Reiniciar();
        Simulador.Bloqueado = true;               // analizado
        Simulador.Unidades = eUnits.Ton_m_C;       // las del usuario: tienen que volver
        Simulador.Pisos.AddRange(Pisos);

        foreach (var m in Muros)
        {
            ModeloFalsoDeMuros.Secciones.Add(new ModeloFalsoDeMuros.SeccionDeArea(m.Seccion, true, m.Espesor, m.Seccion == "MURO20" ? "CONC250" : "MAMPOSTERIA", m.Notas));
        }

        ModeloFalsoDeMuros.Materiales.Add(new ModeloFalsoDeMuros.Material("CONC250", eMatType.Concrete, 250));
        ModeloFalsoDeMuros.Materiales.Add(new ModeloFalsoDeMuros.Material("MAMPOSTERIA", eMatType.Masonry));

        foreach (var c in GrupoB.Append(Servicio).Append(GrupoA))
        {
            ModeloFalsoDeFuerzas.Combinaciones.Add((c, 0, new List<(eCNameType, string, double)>()));
        }

        var n = 0;

        foreach (var m in Muros)
        {
            for (var s = 0; s < Pisos.Length; s++)
            {
                n++;
                var (zb, zt) = (100 * (Pisos[s].Elevacion - Pisos[s].Altura), 100 * Pisos[s].Elevacion);
                var enX = m.Y0 == m.Y1;
                ModeloFalsoDeFuerzas.Piers.Add(new ModeloFalsoDeFuerzas.Pier(m.Pier, Pisos[s].Piso, enX ? 0 : 90, enX ? m.X1 - m.X0 : m.Y1 - m.Y0, m.Espesor,
                    (m.X0 + m.X1) / 2, (m.Y0 + m.Y1) / 2, zb, zt, m.Seccion == "MURO20" ? "CONC250" : "MAMPOSTERIA"));
                var p = new[] { $"P{n}a", $"P{n}b", $"P{n}c", $"P{n}d" };
                ModeloFalsoDeFuerzas.Puntos[p[0]] = (m.X0, m.Y0, zb);
                ModeloFalsoDeFuerzas.Puntos[p[1]] = (m.X1, m.Y1, zb);
                ModeloFalsoDeFuerzas.Puntos[p[2]] = (m.X1, m.Y1, zt);
                ModeloFalsoDeFuerzas.Puntos[p[3]] = (m.X0, m.Y0, zt);
                ModeloFalsoDeMuros.Pano($"W{n}", $"W{n}", Pisos[s].Piso, m.Seccion, m.Pier, "None", p);
                ModeloFalsoDeFuerzas.FuerzasDePiers.AddRange(Fuerzas(m.Pier, Pisos[s].Piso, enX));
            }
        }
    }

    /// <summary>
    /// Las fuerzas de un pier en un piso como las da PierForce (kg y kg·cm, P negativa en compresión), arriba y
    /// abajo: la gravedad con un renglón en cada lugar, cada envolvente con dos (máximo y mínimo); la mayor
    /// P en 1.4 CARGA MAX, el mayor cortante y momento en la envolvente de la dirección del muro (el mínimo,
    /// para que se vea que se escribe con su signo); la del grupo A, diez veces mayor.
    /// </summary>
    private static IEnumerable<ModeloFalsoDeFuerzas.RenglonDePier> Fuerzas(string pier, string piso, bool enX)
    {
        var g = (piso == "PB" ? 20_000.0 : 10_000.0) * (enX ? 1 : 1.5);

        foreach (var (lugar, k) in new[] { ("Top", 0.9), ("Bottom", 1.0) })
        {
            ModeloFalsoDeFuerzas.RenglonDePier R(string c, double p, double v2, double m3) => new(piso, pier, c, lugar, k * p, k * v2, 0.01 * g, 0, 0.5 * g, k * m3);
            yield return R(GrupoB[0], -1.3 * g, 0.04 * g, 9 * g);
            yield return R(GrupoB[1], -1.5 * g, 0.05 * g, 10 * g);
            var (fx, fy) = enX ? (1.0, 0.3) : (0.3, 1.0);
            yield return R(GrupoB[2], -0.9 * g, fx * 0.50 * g, fx * 70 * g);
            yield return R(GrupoB[2], -1.1 * g, -fx * 0.52 * g, -fx * 72 * g);
            yield return R(GrupoB[3], -0.9 * g, fy * 0.50 * g, fy * 70 * g);
            yield return R(GrupoB[3], -1.1 * g, -fy * 0.52 * g, -fy * 72 * g);
            yield return R(Servicio, -1.0 * g, 0.03 * g, 6 * g);
            yield return R(GrupoA, -15 * g, 5 * g, 700 * g);
        }
    }

    /// <summary>Lo que ELEM. MECA. tiene que decir de un pier en un piso: P, V2 y M3 de mayor valor absoluto (con su signo y su combinación) de las del grupo B.</summary>
    private static (string CP, double P, string CV, double V2, string CM, double M3) Esperado(string pier, string piso)
    {
        var rs = ModeloFalsoDeFuerzas.FuerzasDePiers.Where(r => r.Pier == pier && r.Piso == piso && GrupoB.Contains(r.Combinacion)).ToList();
        var p = rs.OrderByDescending(r => Math.Abs(r.P)).First();
        var v = rs.OrderByDescending(r => Math.Abs(r.V2)).First();
        var m = rs.OrderByDescending(r => Math.Abs(r.M3)).First();
        return (p.Combinacion, p.P, v.Combinacion, v.V2, m.Combinacion, m.M3);
    }

    // ================================================================== 2. los cuadros juntados

    /// <summary>
    /// Interprete.Juntar con dos modulos de prueba: uno «del libro» (avisa, falla y pregunta) y uno «de CadLink»
    /// que los llama. Sin pedirlo, los cuadros salen en su momento (como en CadLinkTrabes y CadLinkModos); con
    /// CadLinkJuntarCuadros, los de un solo boton se guardan y CadLinkCuadros los entrega (botones, macro y
    /// texto); las preguntas salen; lo que no se recogio sale al terminar la corrida; un modulo del libro no
    /// puede pedirlo.
    /// </summary>
    private static void LosCuadrosJuntados()
    {
        Console.WriteLine("[cuadros] un boton de CadLink junta los cuadros de las macros del libro que llama");
        const string delLibro = """
            Sub Avisa()
                MsgBox "Proceso completado." & vbCrLf & vbCrLf & "Muros X : 2", vbInformation
            End Sub

            Sub Falla()
                MsgBox "Error PierForce ret=1", vbCritical
            End Sub

            Function Pregunta() As Long
                Pregunta = MsgBox("¿Sigo?", vbYesNo + vbQuestion)
            End Function

            Sub PideJuntar()
                CadLinkJuntarCuadros True
            End Sub
            """;
        const string deCadLink = """
            Private gRecogidos As String

            Public Sub SinPedirlo()
                Avisa
            End Sub

            Public Sub Juntar()
                Dim c As Variant, r As Long
                CadLinkJuntarCuadros True
                Avisa
                Falla
                r = Pregunta()
                c = CadLinkCuadros()
                gRecogidos = UBound(c, 1) & "|" & c(1, 1) & "|" & c(1, 2) & "|" & c(1, 3) & "|" & c(2, 1) & "|" & c(2, 3) & "|" & r
                If IsEmpty(CadLinkCuadros()) Then gRecogidos = gRecogidos & "|vacío"
                Avisa
                MsgBox "El cuadro final", vbInformation
            End Sub

            Public Function Recogidos() As String
                Recogidos = gRecogidos
            End Function

            Private Function Dobla(ByRef x As Long) As Boolean
                x = x * 2
                Dobla = True
            End Function

            Public Function ComoInstruccion() As Long
                Dim n As Long
                n = 21
                Dobla n
                ComoInstruccion = n
            End Function
            """;
        var libro = Analizador.Leer("M_Libro", delLibro, false);
        var cadlink = Analizador.Leer("CadLinkPrueba", deCadLink, false);
        cadlink.DeCadLink = true;
        var host = new AnfitrionMampo(7);
        var it = new Interprete(new[] { libro, cadlink }, host);

        it.Correr("CadLinkPrueba.SinPedirlo");
        Check("sin CadLinkJuntarCuadros, el cuadro de la macro del libro sale en su momento (CadLinkTrabes y CadLinkModos siguen igual)",
            host.Cuadros.Count == 1 && host.Cuadros[0].Texto.StartsWith("Proceso completado.", StringComparison.Ordinal), host.Textos());

        host.Cuadros.Clear();
        it.Correr("CadLinkPrueba.Juntar");
        var recogidos = Convert.ToString(it.Correr("CadLinkPrueba.Recogidos"), CultureInfo.InvariantCulture) ?? string.Empty;
        Check($"con CadLinkJuntarCuadros, la pregunta sale y los avisos no: salieron «¿Sigo?» y el cuadro final ({host.Cuadros.Count})",
            host.Cuadros.Select(c => c.Texto).SequenceEqual(new[] { "¿Sigo?", "El cuadro final" }), host.Textos());
        Check($"CadLinkCuadros entrega los dos, en orden, con sus botones (vbInformation, vbCritical), la macro y el texto, y después Empty ({recogidos.Replace("\r\n", "/")})",
            recogidos == "2|64|M_Libro.Avisa|Proceso completado.\r\n\r\nMuros X : 2|16|Error PierForce ret=1|7|vacío", recogidos);
        Check("y cada uno va a la bitácora", host.Bitacora.Count(b => b.StartsWith("Cuadro de M_Libro.", StringComparison.Ordinal)) == 3, string.Join(" | ", host.Bitacora));
        Check("el que el módulo no recogió está guardado", it.Juntados.Count == 1 && it.Juntados[0].Macro == "M_Libro.Avisa");
        it.TerminarCuadros(mostrarLosPendientes: true);
        Check("y sale al terminar la corrida, como habría salido (nada se pierde)",
            host.Cuadros.Count == 3 && host.Cuadros[2].Texto.StartsWith("Proceso completado.", StringComparison.Ordinal) && it.Juntados.Count == 0, host.Textos());

        host.Cuadros.Clear();
        it.Correr("CadLinkPrueba.SinPedirlo");
        Check("la corrida siguiente empieza sin juntar", host.Cuadros.Count == 1, host.Textos());

        var numero = 0;

        try
        {
            it.Correr("M_Libro.PideJuntar");
        }
        catch (ErrorVba e)
        {
            numero = e.Numero;
        }

        Check("un módulo del libro no puede pedirlo (error 5)", numero == 5, numero.ToString(CultureInfo.InvariantCulture));

        var doble = Convert.ToInt64(it.Correr("CadLinkPrueba.ComoInstruccion"), CultureInfo.InvariantCulture);
        Check($"una función llamada como instrucción, con su argumento ByRef, como «Recoger nombre, dijo» en CadLinkMampo ({doble})", doble == 42);
    }

    // ================================================================== 3. una conexion por corrida

    /// <summary>
    /// ObjetosCsi: tres macros de la misma corrida (GetObject, el Helper, GetObject) reciben la misma
    /// conexion, aunque la primera y la segunda dejen ETABS en otras unidades; al terminar, ETABS vuelve una
    /// vez a las de antes de la primera. Si ETABS deja de contestar a la mitad, se conecta de nuevo; y la
    /// corrida siguiente hace la suya.
    /// </summary>
    private static void LaConexionDeLaCorrida()
    {
        Console.WriteLine("[conexión] una sola conexión por corrida, y las unidades de vuelta una vez");
        Simulador.Reiniciar();
        Simulador.Unidades = eUnits.Ton_m_C;
        ObjetosCsi.AlTerminarLaMacro();
        var desde = ObjetosCsi.Bitacora.Count;

        var a = ObjetosCsi.Obtener(null, "CSI.ETABS.API.ETABSObject", out _);
        ((cOAPI)a!).SapModel.SetPresentUnits(eUnits.kgf_cm_C);                 // la primera macro no las regresa
        var helper = (HelperCsi)ObjetosCsi.Crear("ETABSv1.Helper", out _)!;
        var b = helper.GetObject("CSI.ETABS.API.ETABSObject");
        ((cOAPI)b!).SapModel.SetPresentUnits(eUnits.kgf_m_C);                  // la segunda tampoco
        var c = ObjetosCsi.Obtener(null, "CSI.ETABS.API.ETABSObject", out _);
        var notas = new List<string>();
        ObjetosCsi.AlTerminarLaMacro(notas.Add);
        var bit = ObjetosCsi.Bitacora.Skip(desde).ToList();
        Check($"tres macros de la misma corrida: una conexión, y la segunda y la tercera reciben esa ({Conectadas(bit)} conexión, {Reusadas(bit)} de la corrida)",
            ReferenceEquals(a, b) && ReferenceEquals(b, c) && Conectadas(bit) == 1 && Reusadas(bit) == 2, string.Join(" | ", bit));
        Check($"al terminar, ETABS vuelve una vez a sus unidades de antes de la primera, Ton-m ({string.Join(" | ", notas)})",
            Simulador.Unidades == eUnits.Ton_m_C && notas.Count(n => n.StartsWith("CadLink regresó ETABS a sus unidades", StringComparison.Ordinal)) == 1
            && notas[0].Contains("de kgf-m-C a Ton-m-C", StringComparison.Ordinal), string.Join(" | ", notas));

        // ETABS deja de contestar a la mitad de la corrida (el usuario lo cerró): la siguiente macro se conecta de nuevo.
        desde = ObjetosCsi.Bitacora.Count;
        var d = ObjetosCsi.Obtener(null, "CSI.ETABS.API.ETABSObject", out _);
        ((cOAPI)d!).ApplicationExit(false);
        var e = ObjetosCsi.Obtener(null, "CSI.ETABS.API.ETABSObject", out _);
        ObjetosCsi.AlTerminarLaMacro();
        bit = ObjetosCsi.Bitacora.Skip(desde).ToList();
        Check("si la conexión de la corrida ya no contesta, la siguiente macro se conecta de nuevo y lo anota",
            e is not null && !ReferenceEquals(d, e) && Conectadas(bit) == 2 && bit.Any(x => x.Contains("ya no contesta: se vuelve a conectar", StringComparison.Ordinal)),
            string.Join(" | ", bit));

        desde = ObjetosCsi.Bitacora.Count;
        var f = ObjetosCsi.Obtener(null, "CSI.ETABS.API.ETABSObject", out _);
        ObjetosCsi.AlTerminarLaMacro();
        Check("la corrida siguiente hace su propia conexión", f is not null && !ReferenceEquals(e, f) && Conectadas(ObjetosCsi.Bitacora.Skip(desde).ToList()) == 1);
        Simulador.Reiniciar();
    }

    private static int Conectadas(IEnumerable<string> bitacora) => bitacora.Count(b => b.Contains(": conectado a ETABS por", StringComparison.Ordinal));

    private static int Reusadas(IEnumerable<string> bitacora) => bitacora.Count(b => b.Contains(": la conexión de esta corrida con ETABS", StringComparison.Ordinal));

    // ================================================================== 4. el boton «LEER TODO DE ETABS»

    // Tres pisos, dos muros de mampostería en X (M1X de 4 m y M2X de 3 m), uno de concreto en Y (M1Y, 3 m) y un
    // antepecho en X en planta baja (AP1X: 1.2 m de largo y 1 m de alto, no llega a la losa).
    private static readonly (string Piso, double Elevacion, double Altura)[] Pisos3 = { ("PB", 3.0, 3.0), ("N1", 5.8, 2.8), ("N2", 8.6, 2.8) };

    // Las secciones dicen en sus notas el material, como las marca el libro: el de la mampostería es uno de su hoja
    // MATERIALES («TABIQUE»), y el de los muros de concreto, «CONCRETO».
    private static readonly (string Pier, double X0, double Y0, double X1, double Y1, string Seccion, double Espesor)[] Muros3 =
    {
        ("M1X", 0, 0, 400, 0, "MAMPO15", 15),
        ("M2X", 0, 500, 300, 500, "MAMPO15", 15),
        ("M1Y", 0, 0, 0, 300, "MURO20", 20),
    };

    // Las combinaciones de las cuatro macros ExportarElemMecanicos… (M2 a M5 del libro), y la «CARGA MAX» del grupo A que dijo el
    // usuario, que las macros del grupo A del libro no toman (toman la del B, «1.4 CARGA MAX»).
    private const string ComboB = "1.3 CM + 1.5 CVMAX";
    private const string Gravedad = "1.4 CARGA MAX";
    private const string CargaA = "1.5 CARGA MAX";
    private static readonly string[] Dinamicas = { "ENVOL X DIN", "ENVOL Y DIN" };
    private static readonly string[] Estaticas = { "ENVOL X", "ENVOL Y" };

    // Las distorsiones que da el modelo: la mayor de cada piso en la dirección de su caso es la que va a ENTREPISO.
    private static readonly double[] DerivasEsperadas = { 0.0021, 0.0019, 0.0025, 0.0022, 0.0018, 0.0015 };

    private static readonly string[] HojasPorNivel = { "M{0}", "CV-{0}", "CS-{0}", "FC-{0}", "MC-{0}", "AP-{0}" };

    private static readonly string[] Niveles = { "PB", "1N", "2N", "3N", "4N", "5N", "6N", "7N", "8N", "9N" };

    /// <summary>
    /// El modelo del boton, con las combinaciones que se pidan (y siempre «1.4 CARGA MAX» y la de servicio, salvo sinGravedad; «1.5
    /// CARGA MAX» con cargaA) y las notas de la sección de mampostería (las del libro: un material de MATERIALES). «pGravedad»: la P
    /// de «1.4 CARGA MAX» en veces la carga del piso (con 1.5 no rige; con más de 1.6 rige la P de todos los muros).
    /// </summary>
    private static void ModeloDelBoton(bool grupoA, bool grupoB, bool din, bool est, bool casos = true, bool sinGravedad = false, string notas = "TABIQUE",
        bool cargaA = false, double pGravedad = 1.5)
    {
        Simulador.Reiniciar();
        ModeloFalsoDeFuerzas.Reiniciar();
        ModeloFalsoDeMuros.Reiniciar();
        ModeloFalsoDeDerivas.Reiniciar();
        Simulador.Bloqueado = true;               // analizado
        Simulador.Unidades = eUnits.Ton_m_C;       // las del usuario: tienen que volver
        Simulador.Pisos.AddRange(Pisos3);
        ModeloFalsoDeMuros.Secciones.Add(new ModeloFalsoDeMuros.SeccionDeArea("MAMPO15", true, 15, "MAMPOSTERIA", notas));
        ModeloFalsoDeMuros.Secciones.Add(new ModeloFalsoDeMuros.SeccionDeArea("MURO20", true, 20, "CONC250", "CONCRETO"));
        ModeloFalsoDeMuros.Materiales.Add(new ModeloFalsoDeMuros.Material("CONC250", eMatType.Concrete, 250));
        ModeloFalsoDeMuros.Materiales.Add(new ModeloFalsoDeMuros.Material("MAMPOSTERIA", eMatType.Masonry));

        var combos = new List<string>();

        if (grupoA)
        {
            combos.Add(GrupoA);
        }

        if (grupoB)
        {
            combos.Add(ComboB);
        }

        if (!sinGravedad)
        {
            combos.Add(Gravedad);
        }

        if (cargaA)
        {
            combos.Add(CargaA);
        }

        if (din)
        {
            combos.AddRange(Dinamicas);
        }

        if (est)
        {
            combos.AddRange(Estaticas);
        }

        combos.Add(Servicio);

        foreach (var c in combos)
        {
            ModeloFalsoDeFuerzas.Combinaciones.Add((c, 0, new List<(eCNameType, string, double)>()));
        }

        if (casos)
        {
            ModeloFalsoDeFuerzas.Casos.Add(("SX_DIN", eLoadCaseType.ResponseSpectrum, 4));
            ModeloFalsoDeFuerzas.Casos.Add(("SY_DIN", eLoadCaseType.ResponseSpectrum, 4));
            ModeloFalsoDeDerivas.Derivas.AddRange(new ModeloFalsoDeDerivas.Deriva[]
            {
                new("PB", "SX_DIN", "X", 0.0021, "7", 400, 0, 300), new("PB", "SX_DIN", "X", 0.0017, "3", 0, 0, 300), new("PB", "SX_DIN", "Y", 0.0004),
                new("N1", "SX_DIN", "X", 0.0025), new("N2", "SX_DIN", "X", 0.0018),
                new("PB", "SY_DIN", "Y", 0.0019), new("PB", "SY_DIN", "X", 0.0005), new("N1", "SY_DIN", "Y", 0.0022), new("N2", "SY_DIN", "Y", 0.0015),
            });
        }

        var n = 0;

        foreach (var m in Muros3)
        {
            for (var s = 0; s < Pisos3.Length; s++)
            {
                n++;
                var (zb, zt) = (100 * (Pisos3[s].Elevacion - Pisos3[s].Altura), 100 * Pisos3[s].Elevacion);
                var enX = m.Y0 == m.Y1;
                ModeloFalsoDeFuerzas.Piers.Add(new ModeloFalsoDeFuerzas.Pier(m.Pier, Pisos3[s].Piso, enX ? 0 : 90, enX ? m.X1 - m.X0 : m.Y1 - m.Y0, m.Espesor,
                    (m.X0 + m.X1) / 2, (m.Y0 + m.Y1) / 2, zb, zt, m.Seccion == "MURO20" ? "CONC250" : "MAMPOSTERIA"));
                var p = new[] { $"P{n}a", $"P{n}b", $"P{n}c", $"P{n}d" };
                ModeloFalsoDeFuerzas.Puntos[p[0]] = (m.X0, m.Y0, zb);
                ModeloFalsoDeFuerzas.Puntos[p[1]] = (m.X1, m.Y1, zb);
                ModeloFalsoDeFuerzas.Puntos[p[2]] = (m.X1, m.Y1, zt);
                ModeloFalsoDeFuerzas.Puntos[p[3]] = (m.X0, m.Y0, zt);
                ModeloFalsoDeMuros.Pano($"W{n}", $"W{n}", Pisos3[s].Piso, m.Seccion, m.Pier, "None", p);
                ModeloFalsoDeFuerzas.FuerzasDePiers.AddRange(FuerzasDelBoton(m.Pier, Pisos3[s].Piso, enX, combos, pGravedad));
            }
        }

        // El antepecho: un paño de mampostería de planta baja con el spandrel AP1X y sin pier.
        ModeloFalsoDeFuerzas.Puntos["AP1a"] = (500, 0, 0);
        ModeloFalsoDeFuerzas.Puntos["AP1b"] = (620, 0, 0);
        ModeloFalsoDeFuerzas.Puntos["AP1c"] = (620, 0, 100);
        ModeloFalsoDeFuerzas.Puntos["AP1d"] = (500, 0, 100);
        ModeloFalsoDeMuros.Pano("WAP1", "WAP1", "PB", "MAMPO15", "None", "AP1X", "AP1a", "AP1b", "AP1c", "AP1d");

        foreach (var c in combos)
        {
            var k = c == GrupoA ? 1.3 : Dinamicas.Contains(c) || Estaticas.Contains(c) ? 2.0 : 1.0;
            ModeloFalsoDeFuerzas.FuerzasDeSpandrels.Add(new ModeloFalsoDeFuerzas.RenglonDePier("PB", "AP1X", c, "Left", -500 * k, 800 * k, 0, 0, 0, 40_000 * k));
            ModeloFalsoDeFuerzas.FuerzasDeSpandrels.Add(new ModeloFalsoDeFuerzas.RenglonDePier("PB", "AP1X", c, "Right", -450 * k, -820 * k, 0, 0, 0, -38_000 * k));
        }
    }

    /// <summary>
    /// Las fuerzas de un pier en un piso (kg y kg·cm, P negativa en compresión), arriba y abajo, de las combinaciones del
    /// modelo. La de gravedad del grupo A es la de mayor P, así que «Combo P» dice el grupo: «1.5 CM + 1.7 CVMAX» con el
    /// grupo A y «1.4 CARGA MAX» con el B. «1.5 CARGA MAX» tiene más P que las dos: si la macro la lee, «Combo P» la dice.
    /// Las envolventes estáticas son 0.8 de las dinámicas: «Combo V2» dice el análisis.
    /// </summary>
    private static IEnumerable<ModeloFalsoDeFuerzas.RenglonDePier> FuerzasDelBoton(string pier, string piso, bool enX, IReadOnlyCollection<string> combos,
        double pGravedad = 1.5)
    {
        var g = (piso == "PB" ? 20_000.0 : piso == "N1" ? 12_000.0 : 6_000.0) * (enX ? 1 : 1.5);
        var (fx, fy) = enX ? (1.0, 0.3) : (0.3, 1.0);

        // M2X en planta baja toma más sismo: que RESUMEN tenga un muro que no pasa por cortante.
        var sismo = pier == "M2X" && piso == "PB" ? 2.5 : 1.0;
        var lista = new List<ModeloFalsoDeFuerzas.RenglonDePier>();

        foreach (var (lugar, k) in new[] { ("Top", 0.9), ("Bottom", 1.0) })
        {
            void R(string c, double p, double v2, double m3) => lista.Add(new(piso, pier, c, lugar, k * p, k * v2, 0.01 * g, 0, 0.5 * g, k * m3));

            foreach (var c in combos)
            {
                var e = Estaticas.Contains(c) ? 0.8 : 1.0;
                var f = c is "ENVOL X DIN" or "ENVOL X" ? fx : fy;

                switch (c)
                {
                    case GrupoA:
                        R(c, -1.6 * g, 0.06 * g, 12 * g);
                        break;
                    case ComboB:
                        R(c, -1.3 * g, 0.04 * g, 9 * g);
                        break;
                    case Gravedad:
                        R(c, -pGravedad * g, 0.05 * g, 10 * g);
                        break;
                    case CargaA:
                        R(c, -1.7 * g, 0.055 * g, 11 * g);
                        break;
                    case Servicio:
                        R(c, -1.0 * g, 0.03 * g, 6 * g);
                        break;
                    default:
                        R(c, -0.9 * g, sismo * e * f * 0.50 * g, sismo * e * f * 70 * g);
                        R(c, -1.1 * g, -sismo * e * f * 0.52 * g, -sismo * e * f * 72 * g);
                        break;
                }
            }
        }

        return lista;
    }

    /// <summary>Una corrida de un boton sobre un libro: el resultado, lo que vio el usuario y lo que anoto ObjetosCsi.</summary>
    private sealed record Corrida(ResultadoMacro R, AnfitrionMampo Host, List<string> Bitacora);

    private static Corrida Correr(MacrosDelLibro macros, LibroCalculo calc, LibroConFormato fmt, string ruta, string macro, params int[] respuestas)
    {
        var host = new AnfitrionMampo(respuestas);
        var desde = ObjetosCsi.Bitacora.Count;
        var r = macros.Correr(macro, calc, fmt, ruta, host, "PANEL");
        return new Corrida(r, host, ObjetosCsi.Bitacora.Skip(desde).ToList());
    }

    private static void ElBoton(string hojas, string salida)
    {
        Console.WriteLine($"[{Libro}] el botón de CadLink «LEER TODO DE ETABS» del PANEL");
        var plantilla = Path.Combine(hojas, Libro);
        var huella = Huella(plantilla);

        // ---- el libro y el botón
        var copia = Path.Combine(salida, "Muros Casa Oaxaca (2).xlsm");
        File.Copy(plantilla, copia, overwrite: true);
        var fuentes = ProyectoVba.Leer(copia);
        var macros = MacrosDelLibro.Leer(copia);
        Check("el libro se reconoce por sus hojas y sus macros, con cualquier nombre, y lleva CadLinkEtabs y CadLinkMampo en memoria",
            MacrosDeCadLink.EsLibroDeMampo(fuentes) && MacrosDeCadLink.Modulos(fuentes).Select(m => m.Nombre).SequenceEqual(new[] { MacrosDeCadLink.ModuloEtabs, MacrosDeCadLink.ModuloMampo })
            && macros.Modulos.Where(m => m.DeCadLink).Select(m => m.Nombre).SequenceEqual(new[] { MacrosDeCadLink.ModuloEtabs, MacrosDeCadLink.ModuloMampo })
            && macros.Modulos.First(m => m.Nombre == "CadLinkMemoria").DeCadLink == false);
        var conMampo = Directory.GetFiles(hojas, "*.xls*").OrderBy(f => f)
            .Where(r => MacrosDelLibro.Leer(r).Modulos.Any(m => m.Nombre == MacrosDeCadLink.ModuloMampo)
                        || BotonesMacro.Leer(r).Values.SelectMany(x => x).Any(x => x.Nombre.StartsWith(MacrosDeCadLink.ModuloMampo + ".", StringComparison.Ordinal)))
            .Select(Path.GetFileName).ToList();
        Check($"de los libros de Plantillas/Hojas, solo Rev. Muros.Mampo trae el botón y el módulo CadLinkMampo ({string.Join(" · ", conMampo)})",
            conMampo.SequenceEqual(new[] { Libro }));
        Check("MacrosDelLibro.Revisar: CadLink corre completo «LEER TODO DE ETABS» (con todo lo que llama)",
            macros.Revisar(MacrosDeCadLink.LeerTodoMampo) is null, macros.Revisar(MacrosDeCadLink.LeerTodoMampo) ?? string.Empty);
        var panel = BotonesMacro.Leer(copia).GetValueOrDefault("PANEL") ?? new List<BotonMacro>();
        var boton = panel.FirstOrDefault(b => b.Macro == MacrosDeCadLink.LeerTodoMampo);
        Check($"el PANEL trae sus 16 botones y el de CadLink, a la derecha de la tabla, a la altura de los dos primeros ({boton?.Texto}: columna {boton?.Columna1}, renglones {boton?.Fila1} a {boton?.Fila2 - 1})",
            panel.Count == 17 && panel.Count(b => !MacrosDeCadLink.EsDeCadLink(b.Macro)) == 16 && boton is { Texto: "LEER TODO DE ETABS", Columna1: 6, Fila1: 5, Fila2: 7 }
            && MacrosDeCadLink.EsDeCadLink(boton.Macro) && MacrosDeCadLink.EsDeCadLink("[0]!" + MacrosDeCadLink.LeerTodoMampo));
        var app = AppDeHoja.Armar(LibroCalculo.Abrir(copia), LibroConFormato.Abrir(copia), "PANEL", "Muros Casa Oaxaca (2).xlsm", panel);
        Check("en la hoja como app el botón va junto al de «ASIGNAR PIER LABELS» (el segundo)",
            app.Botones.Select(b => b.Texto).Take(2).LastOrDefault() == "LEER TODO DE ETABS", string.Join(" | ", app.Botones.Select(b => b.Texto).Take(3)));

        // ---- grupo B y dinámico: una por una contra el botón
        ModeloDelBoton(grupoA: false, grupoB: true, din: true, est: false);
        var unaPorUna = Path.Combine(salida, "mampo-una-por-una.xlsm");
        File.Copy(plantilla, unaPorUna, overwrite: true);
        var calcA = LibroCalculo.Abrir(unaPorUna);
        var fmtA = LibroConFormato.Abrir(unaPorUna);
        var macrosA = MacrosDelLibro.Leer(unaPorUna);
        var hostA = new AnfitrionMampo();
        var reloj = System.Diagnostics.Stopwatch.StartNew();
        var estados = new[] { "Actualizar_LongitudMuros", "Actualizar_DIN_B", "Distorsiones_ETABS", "ActualizarFilasMuros" }
            .Select(m => macrosA.Correr(m, calcA, fmtA, unaPorUna, hostA, "PANEL").Estado).ToList();
        var tUnaPorUna = reloj.Elapsed.TotalSeconds;
        calcA.Guardar(unaPorUna);
        Check($"una por una (botones 2, 3 «DINÁMICO GRUPO B», 7 y 4) las macros terminan y muestran {hostA.Cuadros.Count} cuadros ({tUnaPorUna:0.0} s)",
            estados.All(e => e == EstadoMacro.Terminada) && hostA.Cuadros.Count == 6, string.Join(" | ", hostA.Cuadros.Select(c => c.Texto.Split('\n')[0])));

        ModeloDelBoton(grupoA: false, grupoB: true, din: true, est: false);
        ModeloFalsoDeFuerzas.Seleccionados.Add(Servicio);      // lo que el usuario tenía seleccionado para la salida
        var conBoton = Path.Combine(salida, "mampo-boton.xlsm");
        File.Copy(plantilla, conBoton, overwrite: true);
        var calcB = LibroCalculo.Abrir(conBoton);
        var macrosB = MacrosDelLibro.Leer(conBoton);
        reloj.Restart();
        var b1 = Correr(macrosB, calcB, LibroConFormato.Abrir(conBoton), conBoton, MacrosDeCadLink.LeerTodoMampo);
        var tBoton = reloj.Elapsed.TotalSeconds;
        calcB.Guardar(conBoton);
        var cuadro = b1.Host.Cuadros.LastOrDefault().Texto ?? string.Empty;
        Console.WriteLine("        El cuadro final:");
        Console.WriteLine(string.Join("\n", cuadro.Split("\r\n").Select(l => "        │ " + l)));
        Check($"el botón terminó ({b1.R.Estado}, {b1.R.Pasos} instrucciones, {tBoton:0.0} s)", b1.R.Estado == EstadoMacro.Terminada, $"{b1.R.Mensaje} en {b1.R.Donde}");
        Check("con el botón sale un solo cuadro, de información, sin preguntas", b1.Host.Cuadros.Count == 1 && (b1.Host.Cuadros[0].Botones & 0x70) == 64 && b1.Host.Pedidos.Count == 0,
            b1.Host.Textos());
        Check($"una sola conexión: la del botón, y las cuatro macros que se conectan reciben esa ({Conectadas(b1.Bitacora)} conexión, {Reusadas(b1.Bitacora)} de la corrida)",
            Conectadas(b1.Bitacora) == 1 && Reusadas(b1.Bitacora) == 4, string.Join(" | ", b1.Bitacora));
        Check("ETABS quedó en sus unidades (t, m) sin que CadLink tuviera que regresarlas, y con lo que tenía seleccionado para la salida",
            Simulador.Unidades == eUnits.Ton_m_C && !b1.Host.Bitacora.Any(x => x.StartsWith("CadLink regresó", StringComparison.Ordinal))
            && ModeloFalsoDeFuerzas.Seleccionados.SetEquals(new[] { Servicio }), $"{Simulador.Unidades} · {string.Join(",", ModeloFalsoDeFuerzas.Seleccionados)}");
        Check("y los tres cuadros de las macros (LONGITUD DE MUROS, ELEM. MECA. y ENTREPISO) fueron a la bitácora",
            b1.Host.Bitacora.Count(x => x.StartsWith("Cuadro de ", StringComparison.Ordinal)) == 3,
            string.Join(" | ", b1.Host.Bitacora.Where(x => x.StartsWith("Cuadro de ", StringComparison.Ordinal))));

        // Lo que quedó: lo mismo que una por una.
        var a = LibroCalculo.Abrir(unaPorUna);
        var b = LibroCalculo.Abrir(conBoton);
        var fa = LibroConFormato.Abrir(unaPorUna);
        var fb = LibroConFormato.Abrir(conBoton);
        reloj.Restart();

        foreach (var (hoja, rango) in new[]
                 {
                     ("ELEM. MECA.", new RangoCeldas(1, 1, 700, 34)), ("LONGITUD DE MUROS", new RangoCeldas(1, 1, 410, 14)), ("ENTREPISO", new RangoCeldas(1, 1, 60, 20)),
                     ("RESUMEN", new RangoCeldas(1, 1, 25, 12)),
                 })
        {
            var d = Distintas(a, b, hoja, rango);
            Check($"{hoja} queda igual que con las macros una por una, celda por celda ({a.Valores(hoja, rango).Count} con valor, {d.Count} distintas)",
                d.Count == 0 && a.Valores(hoja, rango).Count > 0, string.Join("; ", d.Take(6)));
        }

        var porNivel = Niveles.Take(3).SelectMany(nv => HojasPorNivel.Select(h => string.Format(CultureInfo.InvariantCulture, h, nv))).ToList();
        var distintasNivel = porNivel.SelectMany(h => Distintas(a, b, h, new RangoCeldas(1, 1, 411, 70))).ToList();
        Check($"las hojas por nivel de PB, 1N y 2N ({porNivel.Count}: M, CV, CS, FC, MC y AP) quedan igual, celda por celda ({distintasNivel.Count} distintas, {reloj.Elapsed.TotalSeconds:0.0} s)",
            distintasNivel.Count == 0, string.Join("; ", distintasNivel.Take(6)));
        var ocultas = fa.Hojas.Select(h => h.Nombre).Where(h => !(fa.Hoja(h)?.FilasOcultas ?? new HashSet<int>()).SetEquals(fb.Hoja(h)?.FilasOcultas ?? new HashSet<int>())).ToList();
        var mpb = fb.Hoja("MPB")!;
        Check($"y en todas las hojas quedan ocultos los mismos renglones (en MPB se ven {Enumerable.Range(10, 400).Count(f => !mpb.FilasOcultas.Contains(f))} de los 400 de muros)",
            ocultas.Count == 0 && !mpb.FilasOcultas.Contains(10) && !mpb.FilasOcultas.Contains(11) && mpb.FilasOcultas.Contains(12) && !mpb.FilasOcultas.Contains(212),
            string.Join(", ", ocultas.Take(8)));

        // Lo que se escribió, contra el modelo.
        string V(LibroCalculo l, string hoja, int fila, int col) => T(l.Valor(hoja, fila, col));
        var derivas = Enumerable.Range(0, 6).Select(k => V(b, "ENTREPISO", 32 + k, 3)).ToList();
        Check($"ENTREPISO C32:C37 tiene la mayor distorsión de cada piso en la dirección de su caso ({string.Join(" · ", derivas)})",
            derivas.SequenceEqual(DerivasEsperadas.Select(F)) && ModeloFalsoDeDerivas.Llamadas == 2);
        Check("ELEM. MECA. dice GRUPO B y dinámico, y M1X en PB: «1.4 CARGA MAX» −30 000 kg, «ENVOL X DIN» −10 400 kg",
            V(b, "ELEM. MECA.", 1, 2).Contains("GRUPO B", StringComparison.Ordinal) && V(b, "ELEM. MECA.", 2, 2).Contains("ENVOL X DIN", StringComparison.Ordinal)
            && V(b, "ELEM. MECA.", 6, 2) == "M1X" && V(b, "ELEM. MECA.", 6, 3) == Gravedad && V(b, "ELEM. MECA.", 6, 4) == "-30000"
            && V(b, "ELEM. MECA.", 6, 5) == "ENVOL X DIN" && V(b, "ELEM. MECA.", 6, 6) == "-10400",
            $"{V(b, "ELEM. MECA.", 1, 2)} · {V(b, "ELEM. MECA.", 6, 3)} {V(b, "ELEM. MECA.", 6, 4)} · {V(b, "ELEM. MECA.", 6, 5)} {V(b, "ELEM. MECA.", 6, 6)}");
        Check($"el antepecho AP1X quedó en ELEM. MECA. desde la fila 412 ({V(b, "ELEM. MECA.", 416, 2)})", V(b, "ELEM. MECA.", 416, 2) == "AP1X" && V(b, "ELEM. MECA.", 517, 2).Length == 0);

        // El cuadro final, contra RESUMEN y lo que dijo cada macro.
        var resumen = ResumenEsperado(b);
        var faltan = resumen.Where(l => !cuadro.Contains(l, StringComparison.Ordinal)).ToList();
        Check($"el cuadro dice el grupo y el análisis, y por qué: grupo B («1.3 CM + 1.5 CVMAX») y dinámico («ENVOL X DIN» y «ENVOL Y DIN»)",
            cuadro.StartsWith("Se leyó todo de ETABS.", StringComparison.Ordinal)
            && cuadro.Contains("Grupo B (el modelo tiene «1.3 CM + 1.5 CVMAX» y no «1.5 CM + 1.7 CVMAX») y análisis dinámico (el modelo tiene «ENVOL X DIN» y «ENVOL Y DIN»).", StringComparison.Ordinal)
            && !cuadro.Contains("Lo que no se pudo", StringComparison.Ordinal), cuadro);
        Check($"y cuántos muros hay en cada nivel y qué no cumple, como RESUMEN ({resumen.Count} renglones: {string.Join(" / ", resumen.Select(r => r.Trim()))})",
            faltan.Count == 0 && resumen.Count >= 3, "faltan: " + string.Join(" / ", faltan));
        Check("y lo que dijo cada macro: LONGITUD DE MUROS, ELEM. MECA. (3 pisos, 2 muros en X y 1 en Y, 4 de 4 combinaciones), el antepecho y ENTREPISO",
            cuadro.Contains("· LONGITUD DE MUROS (Extract_WallLengths_SumByPier): «Proceso completado. Muros X en filas 2-201 | Muros Y en filas 204+»", StringComparison.Ordinal)
            && cuadro.Contains("· ELEM. MECA. (ExportarElemMecanicosB): «Exportacion completada. · Hoja: ELEM. MECA. · Stories: 3 (sin BASE) · Muros X: 2 (filas 6-205) · Muros Y: 1 (filas 207-407) · Combinaciones: 4 de 4", StringComparison.Ordinal)
            && cuadro.Contains("· Antepechos (AgregarAntepechos \"DIN_B\"): 1 en X y 0 en Y", StringComparison.Ordinal)
            && cuadro.Contains("· ENTREPISO (Distorsiones_ETABS): «Distorsiones elasticas (fuerzas reducidas) escritas en ENTREPISO columna C. · Caso X: SX_DIN · Caso Y: SY_DIN · Stories: 3", StringComparison.Ordinal)
            && cuadro.Contains("· Las hojas por nivel (ActualizarFilasMuros)", StringComparison.Ordinal), cuadro);
        Check("el libro guardado lleva el mismo xl/vbaProject.bin (las macros intactas) y nada de CadLinkMampo: en Excel no sale el botón",
            Huella(conBoton) == huella && !Contiene(conBoton, MacrosDeCadLink.ModuloMampo) && BotonesMacro.Leer(conBoton)["PANEL"].Count == 17
            && LibroConFormato.Abrir(conBoton).Hojas.Count == LibroConFormato.Abrir(plantilla).Hojas.Count);

        // ---- los dos grupos (las dos combinaciones de gravedad de cada uno): pregunta una vez, con el del último encabezado (B) por
        // omisión; «No» es el grupo A
        ModeloDelBoton(grupoA: true, grupoB: true, din: true, est: false, cargaA: true);
        var dos = Path.Combine(salida, "mampo-dos-grupos.xlsm");
        File.Copy(plantilla, dos, overwrite: true);
        var calc2 = LibroCalculo.Abrir(dos);
        var fmt2 = LibroConFormato.Abrir(dos);
        var macros2 = MacrosDelLibro.Leer(dos);
        var b2 = Correr(macros2, calc2, fmt2, dos, MacrosDeCadLink.LeerTodoMampo, 7);
        var pregunta = b2.Host.Cuadros.FirstOrDefault();
        Check("con las combinaciones de los dos grupos pregunta una sola vez, con el grupo B (el del encabezado de la plantilla) por omisión",
            b2.Host.Cuadros.Count == 2 && (pregunta.Botones & 7) == 3 && (pregunta.Botones & 0x70) == 32
            && pregunta.Texto.Contains("los dos grupos: del grupo A, «1.5 CM + 1.7 CVMAX» y «1.5 CARGA MAX», y del grupo B, «1.3 CM + 1.5 CVMAX» y «1.4 CARGA MAX».", StringComparison.Ordinal)
            && pregunta.Texto.Contains("¿Leo los elementos mecánicos del grupo B?", StringComparison.Ordinal)
            && pregunta.Texto.Contains("No: grupo A", StringComparison.Ordinal), b2.Host.Textos());
        Check("con «No» lee el grupo A: ELEM. MECA. dice GRUPO A, M1X en PB «1.5 CARGA MAX» −34 000 kg, y el cuadro dice que lo elegiste",
            V(calc2, "ELEM. MECA.", 1, 2).Contains("GRUPO A", StringComparison.Ordinal) && V(calc2, "ELEM. MECA.", 6, 3) == CargaA && V(calc2, "ELEM. MECA.", 6, 4) == "-34000"
            && b2.Host.Cuadros[^1].Texto.Contains("Grupo A (lo elegiste: el modelo tiene las combinaciones de los dos grupos) y análisis dinámico", StringComparison.Ordinal),
            $"{V(calc2, "ELEM. MECA.", 1, 2)} · {V(calc2, "ELEM. MECA.", 6, 3)} {V(calc2, "ELEM. MECA.", 6, 4)}");
        Check("y como ExportarElemMecanicosA ya toma «1.5 CARGA MAX» (lo dice ELEM. MECA. B2) y no «1.4 CARGA MAX», que el modelo también tiene, el cuadro no trae el aviso del grupo A",
            V(calc2, "ELEM. MECA.", 2, 2).Contains("|  1.5 CARGA MAX  |", StringComparison.Ordinal) && !V(calc2, "ELEM. MECA.", 2, 2).Contains("1.4 CARGA MAX", StringComparison.Ordinal)
            && !b2.Host.Cuadros[^1].Texto.Contains("Aviso del grupo A", StringComparison.Ordinal) && b2.Host.Cuadros[^1].Texto.Contains("Combinaciones: 4 de 4", StringComparison.Ordinal),
            b2.Host.Cuadros[^1].Texto);

        // ---- los dos análisis (y el grupo A solo): pregunta el análisis, con el del encabezado (dinámico); «No» es el estático
        ModeloDelBoton(grupoA: true, grupoB: false, din: true, est: true);
        var b3 = Correr(macros2, calc2, fmt2, dos, MacrosDeCadLink.LeerTodoMampo, 7);
        var cuadro3 = b3.Host.Cuadros.LastOrDefault().Texto ?? string.Empty;
        Check("con las envolventes de los dos análisis pregunta una sola vez, con el dinámico (el del encabezado) por omisión",
            b3.Host.Cuadros.Count == 2 && b3.Host.Cuadros[0].Texto.Contains("¿Leo los elementos mecánicos del análisis dinámico?", StringComparison.Ordinal)
            && b3.Host.Cuadros[0].Texto.Contains("No: estático", StringComparison.Ordinal), b3.Host.Textos());
        Check("con «No» lee el estático del grupo A (ExportarElemMecanicosESTA): «ENVOL X» −8 320 kg en M1X, PB; el encabezado sin DIN",
            V(calc2, "ELEM. MECA.", 1, 2).Contains("GRUPO A", StringComparison.Ordinal) && !V(calc2, "ELEM. MECA.", 2, 2).Contains("DIN", StringComparison.Ordinal)
            && V(calc2, "ELEM. MECA.", 6, 5) == "ENVOL X" && V(calc2, "ELEM. MECA.", 6, 6) == "-8320"
            && cuadro3.Contains("Grupo A (el modelo tiene «1.5 CM + 1.7 CVMAX» y no «1.3 CM + 1.5 CVMAX») y análisis estático (lo elegiste", StringComparison.Ordinal)
            && cuadro3.Contains("· ELEM. MECA. (ExportarElemMecanicosESTA):", StringComparison.Ordinal),
            $"{V(calc2, "ELEM. MECA.", 2, 2)} · {V(calc2, "ELEM. MECA.", 6, 5)} {V(calc2, "ELEM. MECA.", 6, 6)}");
        Check("con el estático no lee las distorsiones (no pide StoryDrifts) y el cuadro dice por qué y qué botón usar",
            ModeloFalsoDeDerivas.Llamadas == 0 && cuadro3.Contains("Distorsiones: no se leyeron, el análisis es estático", StringComparison.Ordinal)
            && cuadro3.Contains("«DISTORSIONES DESDE ETABS»", StringComparison.Ordinal) && (b3.Host.Cuadros[^1].Botones & 0x70) == 48, cuadro3);
        Check("y como ExportarElemMecanicosESTA busca «1.5 CARGA MAX», que este modelo no tiene (tiene «1.4 CARGA MAX»), el cuadro lo dice: lee 3 de sus 4, sin aviso del grupo A",
            cuadro3.Contains("· ELEM. MECA.: el modelo no tiene «1.5 CARGA MAX»; ExportarElemMecanicosESTA lee 3 de sus 4 combinaciones.", StringComparison.Ordinal)
            && !cuadro3.Contains("Aviso del grupo A", StringComparison.Ordinal), cuadro3);

        // ---- «Cancelar» (en la pregunta del grupo): no lee nada
        ModeloDelBoton(grupoA: true, grupoB: true, din: true, est: true, cargaA: true);
        ModeloFalsoDeFuerzas.Seleccionados.Add(Servicio);
        var antes = calc2.Valores("ELEM. MECA.", new RangoCeldas(1, 1, 700, 34));
        var antesL = calc2.Valores("LONGITUD DE MUROS", new RangoCeldas(1, 1, 410, 14));
        var b4 = Correr(macros2, calc2, fmt2, dos, MacrosDeCadLink.LeerTodoMampo, 2);
        var despues = calc2.Valores("ELEM. MECA.", new RangoCeldas(1, 1, 700, 34));
        var despuesL = calc2.Valores("LONGITUD DE MUROS", new RangoCeldas(1, 1, 410, 14));
        Check("con «Cancelar» en la pregunta no lee nada: ningún otro cuadro, ELEM. MECA. y LONGITUD DE MUROS igual, ETABS como estaba",
            b4.R.Estado == EstadoMacro.Terminada && b4.Host.Cuadros.Count == 1 && ModeloFalsoDeDerivas.Llamadas == 0
            && antes.Count == despues.Count && antes.All(kv => Igual(kv.Value, despues.GetValueOrDefault(kv.Key)))
            && antesL.Count == despuesL.Count && antesL.All(kv => Igual(kv.Value, despuesL.GetValueOrDefault(kv.Key)))
            && ModeloFalsoDeFuerzas.Seleccionados.SetEquals(new[] { Servicio }) && Simulador.Unidades == eUnits.Ton_m_C, b4.Host.Textos());

        // ---- ETABS cerrado, o sin analizar: un cuadro y nada más
        ModeloDelBoton(grupoA: false, grupoB: true, din: true, est: false);
        Simulador.Cerrado = true;
        var b5 = Correr(macros2, calc2, fmt2, dos, MacrosDeCadLink.LeerTodoMampo);
        Check("con ETABS cerrado: un cuadro, «No se encontró ETABS abierto», y no se leyó nada",
            b5.Host.Cuadros.Count == 1 && b5.Host.Cuadros[0].Texto.StartsWith("No se encontró ETABS abierto.", StringComparison.Ordinal)
            && b5.Host.Cuadros[0].Texto.Contains("No se leyó nada.", StringComparison.Ordinal), b5.Host.Textos());
        ModeloDelBoton(grupoA: false, grupoB: true, din: true, est: false);
        Simulador.Bloqueado = false;
        var b6 = Correr(macros2, calc2, fmt2, dos, MacrosDeCadLink.LeerTodoMampo);
        Check("sin analizar: un cuadro, «El modelo no tiene resultados», y no se leyó nada",
            b6.Host.Cuadros.Count == 1 && b6.Host.Cuadros[0].Texto.StartsWith("El modelo no tiene resultados.", StringComparison.Ordinal), b6.Host.Textos());

        // ---- una macro falla, falta una combinación y no hay SX_DIN ni SY_DIN: los demás pasos siguen y todo va al cuadro final
        ModeloDelBoton(grupoA: false, grupoB: true, din: true, est: false, casos: false, sinGravedad: true);
        ModeloFalsoDeFuerzas.FallarPierForce = true;
        var b7 = Correr(macros2, calc2, fmt2, dos, MacrosDeCadLink.LeerTodoMampo);
        var cuadro7 = b7.Host.Cuadros.LastOrDefault().Texto ?? string.Empty;
        Check("si una macro falla («Error PierForce ret=1»), sale un solo cuadro, de aviso, que lo dice primero con su paso, y los demás pasos se hicieron",
            b7.R.Estado == EstadoMacro.Terminada && b7.Host.Cuadros.Count == 1 && (b7.Host.Cuadros[0].Botones & 0x70) == 48
            && cuadro7.StartsWith("Se leyó de ETABS lo que se pudo: revisa «Lo que no se pudo».", StringComparison.Ordinal)
            && cuadro7.Contains("· ELEM. MECA. (ExportarElemMecanicosB): «Error PierForce ret=1»", StringComparison.Ordinal)
            && cuadro7.IndexOf("Lo que no se pudo:", StringComparison.Ordinal) < cuadro7.IndexOf("Lo que se hizo:", StringComparison.Ordinal)
            && cuadro7.Contains("· LONGITUD DE MUROS (Extract_WallLengths_SumByPier): «Proceso completado.", StringComparison.Ordinal)
            && !cuadro7.Contains("· ELEM. MECA. (ExportarElemMecanicosB): «Exportacion completada", StringComparison.Ordinal), cuadro7);
        Check("y dice la combinación que falta y que sin SX_DIN ni SY_DIN no se leyeron las distorsiones (sin preguntar)",
            cuadro7.Contains("· ELEM. MECA.: el modelo no tiene «1.4 CARGA MAX»; ExportarElemMecanicosB lee 3 de sus 4 combinaciones.", StringComparison.Ordinal)
            && cuadro7.Contains("· Distorsiones: no se leyeron, el modelo no tiene «SX_DIN» ni «SY_DIN»", StringComparison.Ordinal)
            && b7.Host.Pedidos.Count == 0 && ModeloFalsoDeDerivas.Llamadas == 0, cuadro7);
        ModeloFalsoDeFuerzas.FallarPierForce = false;

        // ---- las notas de la mampostería no son un material de MATERIALES: las revisiones dan #N/A y RESUMEN diría CUMPLE
        ModeloDelBoton(grupoA: false, grupoB: true, din: true, est: false, notas: "MURO DE MAMPOSTERIA");
        var b8 = Correr(macros2, calc2, fmt2, dos, MacrosDeCadLink.LeerTodoMampo);
        var cuadro8 = b8.Host.Cuadros.LastOrDefault().Texto ?? string.Empty;
        Check("si las revisiones de unos muros dan error (el material «MURO DE MAMPOSTERIA» no está en MATERIALES), el cuadro los cuenta por nivel y dice qué revisar",
            b8.Host.Cuadros.Count == 1 && (b8.Host.Cuadros[0].Botones & 0x70) == 48
            && cuadro8.Contains("      Muros con error en sus revisiones (RESUMEN no los cuenta): 2 (CV-PB, CS-PB, FC-PB)", StringComparison.Ordinal)
            && cuadro8.Contains("· PLANTA BAJA: 2 muros dan error en sus revisiones (CV-PB, CS-PB, FC-PB) y RESUMEN no los cuenta entre los que no pasan.", StringComparison.Ordinal)
            && cuadro8.Contains("tiene que ser uno de la hoja MATERIALES, como TABIQUE, o CONCRETO.", StringComparison.Ordinal), cuadro8);

        Simulador.Reiniciar();
        ModeloFalsoDeFuerzas.Reiniciar();
        ModeloFalsoDeMuros.Reiniciar();
        ModeloFalsoDeDerivas.Reiniciar();
    }

    // ================================================================== 5. el grupo A y el B

    /// <summary>Lo que dejó una corrida del botón: el cuadro final, sus botones y el libro calculado.</summary>
    private sealed record DelBoton(Corrida C, LibroCalculo Calc, string Cuadro)
    {
        public int Icono => C.Host.Cuadros.Count > 0 ? C.Host.Cuadros[^1].Botones & 0x70 : -1;

        /// <summary>Lo que quedó en una celda de ELEM. MECA.</summary>
        public string Em(int fila, int col) => T(Calc.Valor("ELEM. MECA.", fila, col));
    }

    /// <summary>El botón sobre una copia nueva del libro (con otro nombre cada vez).</summary>
    private static DelBoton BotonEn(string libro, string salida, string nombre, params int[] respuestas)
    {
        var copia = Path.Combine(salida, nombre);
        File.Copy(libro, copia, overwrite: true);
        var calc = LibroCalculo.Abrir(copia);
        var c = Correr(MacrosDelLibro.Leer(copia), calc, LibroConFormato.Abrir(copia), copia, MacrosDeCadLink.LeerTodoMampo, respuestas);
        return new DelBoton(c, calc, c.Host.Cuadros.LastOrDefault().Texto ?? string.Empty);
    }

    /// <summary>En cuántos de los máximos de ELEM. MECA. (las columnas Combo P, Combo V2 y Combo M3 de cada piso) rige la combinación.</summary>
    private static int Rige(LibroCalculo calc, string combo)
    {
        var n = 0;

        foreach (var (f0, f1) in new[] { (6, 407), (416, 616) })
        {
            for (var f = f0; f <= f1; f++)
            {
                for (var piso = 0; piso < 10; piso++)
                {
                    n += new[] { 3, 5, 7 }.Count(c => T(calc.Valor("ELEM. MECA.", f, c + (10 * piso))) == combo);
                }
            }
        }

        return n;
    }

    private const string AvisoA = "Aviso del grupo A: las macros del grupo A del libro (ExportarElemMecanicosA y ExportarElemMecanicosESTA, de los módulos M2 y M4, " +
                                  "y AgregarAntepechos, de M8) toman «1.4 CARGA MAX», que es la combinación del grupo B, en lugar de «1.5 CARGA MAX». ";

    private const string PermisoA = " Este libro es una copia de antes de la corrección: el libro de CadLink ya toma «1.5 CARGA MAX» en esas tres macros. " +
                                    "Haz una copia nueva del libro (pestaña Hojas de cálculo) y vuelve a pulsar «LEER TODO DE ETABS».";

    private static void LosGrupos(string hojas, string salida)
    {
        Console.WriteLine($"[{Libro}] el grupo A y el B: lo que decide el botón, el libro corregido (tools/muros_grupo_a.py) y el aviso del grupo A en una copia de antes");
        var plantilla = Path.Combine(hojas, Libro);
        var huella = Huella(plantilla);
        var bytes = File.ReadAllBytes(plantilla);

        // ---- el libro de Plantillas/Hojas ya viene corregido; la copia de antes (como venía, para el aviso) la hace el script
        var raiz = Path.GetFullPath(Path.Combine(hojas, "..", "..", "..", "..", ".."));
        var script = Path.Combine(raiz, "tools", "muros_grupo_a.py");
        var comoVenia = Path.Combine(salida, "Rev. Muros.Mampo (como venía).xlsm");
        File.Delete(comoVenia);
        var (codigo0, dijo0) = Python(script, "--deshacer", plantilla, comoVenia);
        Check($"tools/muros_grupo_a.py --deshacer hace una copia con las macros como venían, como las de las memorias de antes ({dijo0.Split('\n')[0].Trim()})",
            codigo0 == 0 && File.Exists(comoVenia), dijo0);

        if (!File.Exists(comoVenia))
        {
            return;
        }

        var antes = ProyectoVba.Leer(comoVenia).Modulos.ToDictionary(m => m.Nombre, m => m.Codigo);
        var despues = ProyectoVba.Leer(plantilla).Modulos.ToDictionary(m => m.Nombre, m => m.Codigo);
        var cambiaron = antes.Keys.Where(k => !despues.TryGetValue(k, out var c) || c != antes[k]).OrderBy(k => k, StringComparer.Ordinal).ToList();

        string Renglones(string modulo)
        {
            var x = antes[modulo].Split("\r\n");
            var y = despues[modulo].Split("\r\n");
            return x.Length != y.Length ? "otro número de renglones"
                : string.Join(" · ", Enumerable.Range(0, x.Length).Where(k => x[k] != y[k]).Select(k => $"{k + 1}: {y[k].Trim()}"));
        }

        var renglones = cambiaron.ToDictionary(m => m, Renglones);
        Check($"el libro de Plantillas/Hojas ya tiene el arreglo: contra la copia de antes cambian solo M2, M4 y M8, un renglón cada uno, y los otros {antes.Count - 3} módulos tienen su código tal cual",
            cambiaron.SequenceEqual(new[] { "M2_ElemMeca_DIN_A", "M4_ElemMeca_EST_A", "M8_ElemMeca_Antepechos" }) && despues.Count == antes.Count
            && renglones["M2_ElemMeca_DIN_A"] == "15: combos(1) = \"1.5 CARGA MAX\"" && renglones["M4_ElemMeca_EST_A"] == "15: combos(1) = \"1.5 CARGA MAX\""
            && renglones["M8_ElemMeca_Antepechos"] == "95: If grupo = \"GRUPO A\" Then combos(1) = \"1.5 CARGA MAX\" Else combos(1) = \"1.4 CARGA MAX\"",
            string.Join(" | ", renglones.Select(kv => $"{kv.Key} {kv.Value}")));
        var partesDistintas = PartesDistintas(comoVenia, plantilla);
        Check($"y de la copia solo cambia xl/vbaProject.bin: las demás partes son iguales byte por byte ({string.Join(", ", partesDistintas)})",
            partesDistintas.SequenceEqual(new[] { "xl/vbaProject.bin" }));
        var macros = MacrosDelLibro.Leer(plantilla);
        Check("CadLink lee las macros corregidas del libro y corre completas las del grupo A y el botón",
            new[] { "ExportarElemMecanicosA", "ExportarElemMecanicosESTA", "AgregarAntepechos", MacrosDeCadLink.LeerTodoMampo }.All(m => macros.Revisar(m) is null)
            && MacrosDeCadLink.EsLibroDeMampo(ProyectoVba.Leer(plantilla)),
            string.Join(" | ", new[] { "ExportarElemMecanicosA", "ExportarElemMecanicosESTA", "AgregarAntepechos" }.Select(m => macros.Revisar(m) ?? "bien")));

        // Cada parte en su método: cada corrida del botón abre el libro entero (casi un millón de fórmulas), y así se suelta al
        // terminar la parte.
        ConElLibroDeAhora(plantilla, salida);
        ConUnaCopiaDeAntes(comoVenia, salida);
        ConUnaSolaCargaMax(plantilla, comoVenia, salida);
        LosDelGrupoB(plantilla, salida);
        ElScript(script, plantilla, comoVenia, salida, despues);
        Check("el libro de Plantillas/Hojas no se tocó (el script trabaja en copias)",
            Huella(plantilla) == huella && File.ReadAllBytes(plantilla).AsSpan().SequenceEqual(bytes));

        Simulador.Reiniciar();
        ModeloFalsoDeFuerzas.Reiniciar();
        ModeloFalsoDeMuros.Reiniciar();
        ModeloFalsoDeDerivas.Reiniciar();
    }

    /// <summary>El libro de ahora (corregido) con modelos del grupo A y del B: lee «1.5 CARGA MAX» en el grupo A, sin aviso.</summary>
    private static void ConElLibroDeAhora(string plantilla, string salida)
    {
        ModeloDelBoton(grupoA: true, grupoB: false, din: true, est: false, sinGravedad: true, cargaA: true);
        var c1 = BotonEn(plantilla, salida, "mampo-grupo-a-corregido.xlsm");
        Console.WriteLine("        El cuadro final con un modelo del grupo A y el libro de ahora:");
        Console.WriteLine(string.Join("\n", c1.Cuadro.Split("\r\n").Select(l => "        │ " + l)));
        Check("un modelo del grupo A («1.5 CM + 1.7 CVMAX» y «1.5 CARGA MAX») es del grupo A, sin preguntar, por su «CM + CVMAX»",
            c1.C.R.Estado == EstadoMacro.Terminada && c1.C.Host.Cuadros.Count == 1
            && c1.Cuadro.Contains("Grupo A (el modelo tiene «1.5 CM + 1.7 CVMAX» y no «1.3 CM + 1.5 CVMAX») y análisis dinámico", StringComparison.Ordinal), c1.C.Host.Textos());
        Check($"con el libro de ahora, ExportarElemMecanicosA lee «1.5 CARGA MAX» (4 de 4): «Combo P» de M1X en PB es «{c1.Em(6, 3)}» {c1.Em(6, 4)}, el de AP1X en el encabezado de los antepechos",
            c1.Em(2, 2).Contains("|  1.5 CARGA MAX  |", StringComparison.Ordinal) && !c1.Em(2, 2).Contains("1.4 CARGA MAX", StringComparison.Ordinal)
            && c1.Em(413, 2).Contains("|  1.5 CARGA MAX  |", StringComparison.Ordinal)
            && c1.Em(6, 3) == CargaA && c1.Em(6, 4) == "-34000" && Rige(c1.Calc, CargaA) == 9
            && c1.Cuadro.Contains("Combinaciones: 4 de 4", StringComparison.Ordinal), $"{c1.Em(2, 2)} · {c1.Em(413, 2)}");
        Check("y el aviso del grupo A no sale: un cuadro de información, «Se leyó todo de ETABS.»",
            c1.Icono == 64 && c1.C.Host.Cuadros.Count == 1 && c1.Cuadro.StartsWith("Se leyó todo de ETABS.\r\n", StringComparison.Ordinal)
            && !c1.Cuadro.Contains("Aviso del grupo A", StringComparison.Ordinal) && !c1.Cuadro.Contains("Lo que no se pudo", StringComparison.Ordinal), c1.Cuadro);

        ModeloDelBoton(grupoA: true, grupoB: false, din: false, est: true, sinGravedad: true, cargaA: true);
        var c2 = BotonEn(plantilla, salida, "mampo-grupo-a-est-corregido.xlsm");
        Check("ExportarElemMecanicosESTA también lee «1.5 CARGA MAX» (análisis estático)",
            c2.Cuadro.Contains("· ELEM. MECA. (ExportarElemMecanicosESTA):", StringComparison.Ordinal) && c2.Em(2, 2).Contains("|  1.5 CARGA MAX  |  ENVOL X  |", StringComparison.Ordinal)
            && c2.Em(6, 3) == CargaA && !c2.Cuadro.Contains("Aviso del grupo A", StringComparison.Ordinal), $"{c2.Em(2, 2)} · {c2.Em(6, 3)}");

        ModeloDelBoton(grupoA: false, grupoB: true, din: true, est: false, cargaA: true);
        var c3 = BotonEn(plantilla, salida, "mampo-grupo-b-corregido.xlsm");
        Check("y el grupo B sigue con «1.4 CARGA MAX», también en los antepechos (M8 la cambia solo en el grupo A)",
            c3.Em(1, 2).Contains("GRUPO B", StringComparison.Ordinal) && c3.Em(2, 2).Contains("|  1.4 CARGA MAX  |", StringComparison.Ordinal)
            && c3.Em(413, 2).Contains("|  1.4 CARGA MAX  |", StringComparison.Ordinal) && Rige(c3.Calc, CargaA) == 0 && c3.Em(6, 3) == Gravedad,
            $"{c3.Em(2, 2)} · {c3.Em(413, 2)} · {c3.Em(6, 3)}");

        ModeloDelBoton(grupoA: true, grupoB: false, din: true, est: false);
        var c4 = BotonEn(plantilla, salida, "mampo-grupo-a-sin-carga-a.xlsm");
        Check("un modelo del grupo A con «1.4 CARGA MAX» y sin «1.5 CARGA MAX»: la macro ya no lee la del grupo B y el cuadro dice que falta la suya (3 de 4)",
            c4.Em(2, 2).Contains("|  1.5 CARGA MAX  |", StringComparison.Ordinal) && Rige(c4.Calc, Gravedad) == 0 && c4.Em(6, 3) == GrupoA
            && c4.Cuadro.Contains("· ELEM. MECA.: el modelo no tiene «1.5 CARGA MAX»; ExportarElemMecanicosA lee 3 de sus 4 combinaciones.", StringComparison.Ordinal)
            && !c4.Cuadro.Contains("Aviso del grupo A", StringComparison.Ordinal), c4.Cuadro);

    }

    /// <summary>Una copia de antes (las macros como venían) con modelos del grupo A: el aviso del grupo A.</summary>
    private static void ConUnaCopiaDeAntes(string comoVenia, string salida)
    {
        ModeloDelBoton(grupoA: true, grupoB: false, din: true, est: false, sinGravedad: true, cargaA: true);
        var a = BotonEn(comoVenia, salida, "mampo-grupo-a.xlsm");
        Console.WriteLine("        El cuadro final con un modelo del grupo A y una copia de antes:");
        Console.WriteLine(string.Join("\n", a.Cuadro.Split("\r\n").Select(l => "        │ " + l)));
        Check($"con una copia de antes, ExportarElemMecanicosA toma «1.4 CARGA MAX» (ELEM. MECA. B2), lee 3 de 4 y no ve «1.5 CARGA MAX»: «Combo P» de M1X en PB es «{a.Em(6, 3)}» {a.Em(6, 4)}",
            a.Em(1, 2).Contains("GRUPO A", StringComparison.Ordinal) && a.Em(2, 2).Contains("|  1.4 CARGA MAX  |", StringComparison.Ordinal)
            && a.Em(6, 3) == GrupoA && a.Em(6, 4) == "-32000" && Rige(a.Calc, CargaA) == 0
            && a.Cuadro.Contains("· ELEM. MECA. (ExportarElemMecanicosA): «Exportacion completada.", StringComparison.Ordinal)
            && a.Cuadro.Contains("Combinaciones: 3 de 4", StringComparison.Ordinal), a.Cuadro);
        Check("el cuadro final lo dice claro, de aviso, antes de los muros: la macro saltó «1.4 CARGA MAX» y «1.5 CARGA MAX» no entró; con una copia nueva del libro ya no pasa",
            a.Icono == 48 && a.Cuadro.StartsWith("Se leyó todo de ETABS. Lee el aviso del grupo A.", StringComparison.Ordinal)
            && a.Cuadro.Contains(AvisoA + "El modelo no la tiene: las macros la saltaron sin avisar, y «1.5 CARGA MAX», que el modelo sí tiene, " +
                                 "no entró en los máximos de P, V2 y M3 de ELEM. MECA." + PermisoA, StringComparison.Ordinal)
            && a.Cuadro.IndexOf("Aviso del grupo A", StringComparison.Ordinal) < a.Cuadro.IndexOf("Muros por nivel", StringComparison.Ordinal), a.Cuadro);
        Check("y no pide agregar «1.4 CARGA MAX» al modelo: no hay «Lo que no se pudo»",
            !a.Cuadro.Contains("Lo que no se pudo", StringComparison.Ordinal) && !a.Cuadro.Contains("el modelo no tiene «1.4 CARGA MAX»", StringComparison.Ordinal), a.Cuadro);

        // ---- una copia de antes con un modelo hecho para las macros como venían («1.5 CM + 1.7 CVMAX» y «1.4 CARGA MAX»): «1.4» entra
        ModeloDelBoton(grupoA: true, grupoB: false, din: true, est: false);
        var viejo = BotonEn(comoVenia, salida, "mampo-grupo-a-viejo.xlsm");
        Check("con «1.5 CM + 1.7 CVMAX» y «1.4 CARGA MAX» es del grupo A; con la copia de antes, «1.4 CARGA MAX» entró en los máximos (4 de 4) y no rige en ninguno",
            viejo.Cuadro.Contains("Grupo A (el modelo tiene «1.5 CM + 1.7 CVMAX» y no «1.3 CM + 1.5 CVMAX»)", StringComparison.Ordinal)
            && viejo.Cuadro.Contains("Combinaciones: 4 de 4", StringComparison.Ordinal) && viejo.Icono == 48
            && viejo.Cuadro.Contains(AvisoA + "El modelo tiene «1.4 CARGA MAX»: entró en los máximos de P, V2 y M3 de ELEM. MECA. y no rige en ninguno." + PermisoA,
                StringComparison.Ordinal), viejo.Cuadro);
        ModeloDelBoton(grupoA: true, grupoB: false, din: true, est: false, pGravedad: 1.65);
        var rige = BotonEn(comoVenia, salida, "mampo-grupo-a-rige.xlsm");
        var n = Rige(rige.Calc, Gravedad);
        Check($"y si «1.4 CARGA MAX» es la de mayor P, el aviso dice en cuántos máximos rige ({n}: la P de los 3 muros en los 3 pisos)",
            n == 9 && rige.Em(6, 3) == Gravedad
            && rige.Cuadro.Contains("El modelo tiene «1.4 CARGA MAX»: entró en los máximos de P, V2 y M3 de ELEM. MECA. y rige en 9 de ellos." + PermisoA, StringComparison.Ordinal),
            rige.Cuadro);

    }

    /// <summary>Un modelo con solo «1.5 CARGA MAX» de las cuatro de gravedad: es del grupo A, con el libro de ahora y con una copia de antes.</summary>
    private static void ConUnaSolaCargaMax(string plantilla, string comoVenia, string salida)
    {
        ModeloDelBoton(grupoA: false, grupoB: false, din: true, est: false, sinGravedad: true, cargaA: true);
        var soloA = BotonEn(plantilla, salida, "mampo-solo-carga-a.xlsm");
        Check("con solo «1.5 CARGA MAX» es del grupo A, sin preguntar; con el libro de ahora la lee y dice la que le falta (3 de 4), sin aviso",
            soloA.C.Host.Cuadros.Count == 1 && soloA.Em(1, 2).Contains("GRUPO A", StringComparison.Ordinal) && soloA.Em(6, 3) == CargaA
            && soloA.Cuadro.Contains("Grupo A (el modelo no tiene «1.5 CM + 1.7 CVMAX» ni «1.3 CM + 1.5 CVMAX», y tiene «1.5 CARGA MAX», la del grupo A, y no «1.4 CARGA MAX»)", StringComparison.Ordinal)
            && soloA.Cuadro.Contains("· ELEM. MECA.: el modelo no tiene «1.5 CM + 1.7 CVMAX»; ExportarElemMecanicosA lee 3 de sus 4 combinaciones.", StringComparison.Ordinal)
            && !soloA.Cuadro.Contains("Aviso del grupo A", StringComparison.Ordinal), soloA.Cuadro);
        ModeloDelBoton(grupoA: false, grupoB: false, din: true, est: false, sinGravedad: true, cargaA: true);
        var soloAntes = BotonEn(comoVenia, salida, "mampo-solo-carga-a-antes.xlsm");
        Check("y con una copia de antes: lee 2 de 4 y trae el aviso",
            soloAntes.Cuadro.Contains("· ELEM. MECA.: el modelo no tiene «1.5 CM + 1.7 CVMAX»; ExportarElemMecanicosA lee 2 de sus 4 combinaciones.", StringComparison.Ordinal)
            && soloAntes.Cuadro.Contains(AvisoA + "El modelo no la tiene", StringComparison.Ordinal), soloAntes.Cuadro);
    }

    /// <summary>Los modelos que son del grupo B (o que no dicen el grupo): sin aviso.</summary>
    private static void LosDelGrupoB(string plantilla, string salida)
    {
        ModeloDelBoton(grupoA: false, grupoB: false, din: true, est: false);
        var soloB = BotonEn(plantilla, salida, "mampo-solo-carga-b.xlsm");
        Check("con solo «1.4 CARGA MAX» es del grupo B, sin preguntar ni aviso; dice la que le falta (3 de 4)",
            soloB.C.Host.Cuadros.Count == 1 && soloB.Em(1, 2).Contains("GRUPO B", StringComparison.Ordinal)
            && soloB.Cuadro.Contains("Grupo B (el modelo no tiene «1.5 CM + 1.7 CVMAX» ni «1.3 CM + 1.5 CVMAX», y tiene «1.4 CARGA MAX», la del grupo B, y no «1.5 CARGA MAX»)", StringComparison.Ordinal)
            && soloB.Cuadro.Contains("· ELEM. MECA.: el modelo no tiene «1.3 CM + 1.5 CVMAX»; ExportarElemMecanicosB lee 3 de sus 4 combinaciones.", StringComparison.Ordinal)
            && !soloB.Cuadro.Contains("Aviso del grupo A", StringComparison.Ordinal), soloB.Cuadro);
        ModeloDelBoton(grupoA: true, grupoB: true, din: true, est: false);
        var dosCm = BotonEn(plantilla, salida, "mampo-dos-cm.xlsm");
        Check("con las dos «CM + CVMAX» y solo «1.4 CARGA MAX» es del grupo B, sin preguntar",
            dosCm.C.Host.Cuadros.Count == 1 && dosCm.Em(1, 2).Contains("GRUPO B", StringComparison.Ordinal) && dosCm.Icono == 64
            && dosCm.Cuadro.Contains("Grupo B (el modelo tiene «1.5 CM + 1.7 CVMAX» y «1.3 CM + 1.5 CVMAX», y tiene «1.4 CARGA MAX», la del grupo B, y no «1.5 CARGA MAX»)", StringComparison.Ordinal),
            dosCm.Cuadro);
        ModeloDelBoton(grupoA: false, grupoB: false, din: true, est: false, sinGravedad: true);
        var ninguna = BotonEn(plantilla, salida, "mampo-sin-gravedad.xlsm");
        Check("sin ninguna de las cuatro, el del último encabezado (B en la plantilla), y lo dice",
            ninguna.Em(1, 2).Contains("GRUPO B", StringComparison.Ordinal)
            && ninguna.Cuadro.Contains("Grupo B (el del último encabezado de ELEM. MECA.: el modelo no tiene las combinaciones de gravedad de ningún grupo («1.5 CM + 1.7 CVMAX» y «1.5 CARGA MAX» del A, «1.3 CM + 1.5 CVMAX» y «1.4 CARGA MAX» del B))", StringComparison.Ordinal),
            ninguna.Cuadro);

        // ---- el grupo B, como lo dijo el usuario: sin aviso
        ModeloDelBoton(grupoA: false, grupoB: true, din: true, est: false);
        var b = BotonEn(plantilla, salida, "mampo-grupo-b.xlsm");
        Check("un modelo del grupo B («1.3 CM + 1.5 CVMAX» y «1.4 CARGA MAX») es del grupo B, con 4 de 4 y sin aviso",
            b.Icono == 64 && b.Cuadro.StartsWith("Se leyó todo de ETABS.\r\n", StringComparison.Ordinal) && !b.Cuadro.Contains("Aviso del grupo A", StringComparison.Ordinal)
            && b.Cuadro.Contains("Combinaciones: 4 de 4", StringComparison.Ordinal), b.Cuadro);
    }

    /// <summary>El script: sobre el libro de ahora no escribe; sobre la copia de antes la deja con las macros del libro.</summary>
    private static void ElScript(string script, string plantilla, string comoVenia, string salida, IReadOnlyDictionary<string, string> despues)
    {
        var (otraVez, dijo2) = Python(script, plantilla, Path.Combine(salida, "otra.xlsm"));
        Check("sobre el libro ya corregido el script no escribe nada y dice por qué", otraVez != 0 && dijo2.Contains("ya está corregido", StringComparison.Ordinal)
            && !File.Exists(Path.Combine(salida, "otra.xlsm")), dijo2);
        var corregido = Path.Combine(salida, "Rev. Muros.Mampo (copia de antes, corregida).xlsm");
        File.Delete(corregido);
        var (codigo3, dijo3) = Python(script, comoVenia, corregido);
        var deNuevo = File.Exists(corregido) ? ProyectoVba.Leer(corregido).Modulos.ToDictionary(m => m.Nombre, m => m.Codigo) : new Dictionary<string, string>();
        Check("y una copia de antes, corregida con el script, queda con las macros del libro de ahora (las 73, con el mismo código) y sus demás partes iguales",
            codigo3 == 0 && deNuevo.Count == despues.Count && despues.All(kv => deNuevo.GetValueOrDefault(kv.Key) == kv.Value)
            && File.Exists(corregido) && PartesDistintas(corregido, plantilla).Count <= 1, dijo3);
    }

    /// <summary>Corre un script de tools con python3 (o python): el código de salida y lo que dijo.</summary>
    internal static (int Codigo, string Dijo) Python(string script, params string[] argumentos)
    {
        foreach (var exe in new[] { "python3", "python" })
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo(exe) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
                psi.ArgumentList.Add(script);

                foreach (var a in argumentos)
                {
                    psi.ArgumentList.Add(a);
                }

                using var p = System.Diagnostics.Process.Start(psi)!;
                var o = p.StandardOutput.ReadToEndAsync();
                var e = p.StandardError.ReadToEnd();
                p.WaitForExit();
                return (p.ExitCode, o.Result + e);
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // Sin ese ejecutable: el siguiente.
            }
        }

        return (-1, "no encontré python3 ni python");
    }

    /// <summary>Las partes de dos libros (.xlsm) que no son iguales byte por byte, o que solo tiene uno.</summary>
    internal static List<string> PartesDistintas(string a, string b)
    {
        using var za = System.IO.Compression.ZipFile.OpenRead(a);
        using var zb = System.IO.Compression.ZipFile.OpenRead(b);

        static byte[] Leer(System.IO.Compression.ZipArchiveEntry e)
        {
            using var s = e.Open();
            using var m = new MemoryStream();
            s.CopyTo(m);
            return m.ToArray();
        }

        var nombres = za.Entries.Select(e => e.FullName).Union(zb.Entries.Select(e => e.FullName)).ToList();
        return nombres.Where(n => za.GetEntry(n) is not { } x || zb.GetEntry(n) is not { } y || !Leer(x).AsSpan().SequenceEqual(Leer(y))).ToList();
    }

    /// <summary>
    /// Lo que el cuadro final tiene que decir de RESUMEN, calculado aquí de sus celdas: por cada nivel con muros (C a L), los
    /// muros de cada sistema (renglones 8, 9, 10 y 20), el estado (21) y las revisiones que no pasan (11 a 18).
    /// </summary>
    private static List<string> ResumenEsperado(LibroCalculo l)
    {
        int N(int f, int c) => l.Valor("RESUMEN", f, c) is double d ? (int)d : 0;
        var res = new List<string>();
        var sistemas = new[] { (8, "de mampostería confinada"), (9, "de mampostería con refuerzo interior"), (10, "de concreto"), (20, "de mampostería no confinada") };

        for (var c = 3; c <= 12; c++)
        {
            var n = sistemas.Sum(s => N(s.Item1, c));

            if (n == 0)
            {
                continue;
            }

            var cuales = string.Join(", ", sistemas.Where(s => N(s.Item1, c) > 0).Select(s => $"{N(s.Item1, c)} {s.Item2}"));
            res.Add($"   {T(l.Valor("RESUMEN", 7, c))}: {n} {(n == 1 ? "muro" : "muros")} ({cuales}): {T(l.Valor("RESUMEN", 21, c)).ToUpperInvariant()}\r\n");

            for (var f = 11; f <= 18; f++)
            {
                if (N(f, c) > 0)
                {
                    res.Add($"      {T(l.Valor("RESUMEN", f, 1))}: {N(f, c)}\r\n");
                }
            }
        }

        return res;
    }

    private static List<string> Distintas(LibroCalculo a, LibroCalculo b, string hoja, RangoCeldas rango)
    {
        var va = a.Valores(hoja, rango);
        var vb = b.Valores(hoja, rango);
        return va.Keys.Union(vb.Keys).Where(k => !Igual(va.GetValueOrDefault(k), vb.GetValueOrDefault(k)))
            .Select(k => $"{hoja}!{LibroConFormato.NombreColumna(k.Columna)}{k.Fila} ({T(va.GetValueOrDefault(k))} / {T(vb.GetValueOrDefault(k))})").ToList();
    }

    // La fecha y la hora del encabezado (Format(Now, "DD/MM/YYYY HH:MM")) cambian de una corrida a otra.
    private static bool Igual(object? x, object? y) => SinFecha(T(x)) == SinFecha(T(y));

    private static string SinFecha(string s) => Regex.Replace(s, @"\d{2}/\d{2}/\d{4} \d{2}:\d{2}", "(fecha)");

    private static string T(object? v) => v is double d ? d.ToString("R", CultureInfo.InvariantCulture) : Convert.ToString(v, CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;

    private static string Huella(string libro)
    {
        using var z = System.IO.Compression.ZipFile.OpenRead(libro);
        using var s = z.GetEntry("xl/vbaProject.bin")!.Open();
        return Convert.ToHexString(SHA256.HashData(s));
    }

    /// <summary>Si alguna parte del archivo (los XML y el proyecto de VBA) menciona un texto.</summary>
    private static bool Contiene(string libro, string texto)
    {
        using var z = System.IO.Compression.ZipFile.OpenRead(libro);

        foreach (var e in z.Entries)
        {
            using var s = e.Open();
            using var m = new MemoryStream();
            s.CopyTo(m);
            var bytes = m.ToArray();

            if (System.Text.Encoding.UTF8.GetString(bytes).Contains(texto, StringComparison.OrdinalIgnoreCase)
                || System.Text.Encoding.Latin1.GetString(bytes).Contains(texto, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>El anfitrion de estas pruebas: anota cada cuadro con sus botones y contesta las preguntas con las respuestas dadas.</summary>
    private sealed class AnfitrionMampo : IAnfitrionVba
    {
        private readonly Queue<int> _respuestas;

        public AnfitrionMampo(params int[] respuestas) => _respuestas = new Queue<int>(respuestas);

        public List<(string Texto, int Botones, string Titulo)> Cuadros { get; } = new();

        public List<string> Pedidos { get; } = new();

        public List<string> Bitacora { get; } = new();

        public string Textos() => string.Join(" | ", Cuadros.Select(c => c.Texto.Split('\n')[0].Trim()));

        public int Mensaje(string texto, int botones, string titulo)
        {
            Cuadros.Add((texto, botones, titulo));
            return (botones & 7) is 3 or 4 ? (_respuestas.Count > 0 ? _respuestas.Dequeue() : 6) : 1;
        }

        public string? Pedir(string texto, string titulo, string porOmision)
        {
            Pedidos.Add(texto);
            return null;
        }

        public void Estado(string? texto)
        {
        }

        public void Anotar(string linea) => Bitacora.Add(linea);

        public void Esperar()
        {
        }

        public ObjetoExterno? Crear(string clase) => ObjetosCsi.Crear(clase, out var i) is { } o ? new ObjetoExterno(o, i) : null;

        public ObjetoExterno? Obtener(string? ruta, string? clase) => ObjetosCsi.Obtener(ruta, clase, out var i) is { } o ? new ObjetoExterno(o, i) : null;

        public Type? Tipo(string nombre) => ObjetosCsi.Tipo(nombre);

        public IEnumerable<Type> QuienDeclara(string miembro) => ObjetosCsi.QuienDeclara(miembro);

        public void AlTerminar() => ObjetosCsi.AlTerminarLaMacro(Bitacora.Add);
    }
}
