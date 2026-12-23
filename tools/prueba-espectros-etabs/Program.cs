using CadLink.Etabs;
using ETABSv1;

// =====================================================================================
//  PRUEBA EJECUTABLE DE LOS ESPECTROS A ETABS
// =====================================================================================
//  Con un ETABS de prueba (EtabsFalso) que tiene las firmas de la API de ETABS: como el de
//  verdad, su FuncRS no trae SetUser ni SetFromFile, y las funciones del usuario entran por la
//  tabla «Functions - Response Spectrum - User Defined». Se recorre el mismo camino que el
//  boton «Espectros a» de CadLink: conectar, ver si esta bloqueado, desbloquear, cargar y leer.
//
//      cd tools/prueba-espectros-etabs
//      dotnet run
// =====================================================================================

var fallos = 0;

void Check(string que, bool ok, string detalle = "")
{
    Console.WriteLine($"  {(ok ? "OK   " : "FALLA")} {que}" + (ok || detalle.Length == 0 ? string.Empty : "   — " + detalle));
    if (!ok)
    {
        fallos++;
    }
}

// La libreria de prueba esta junto a esta prueba: CadLink la carga como cargaria la de ETABS.
EtabsAssembly.RutaConfigurada = Path.Combine(AppContext.BaseDirectory, "ETABSv1.dll");

static (string, double[], double[], string?) Espectro(string nombre, int puntos, double meseta)
{
    var t = Enumerable.Range(0, puntos).Select(i => Math.Round(i * 0.02, 4)).ToArray();
    var a = t.Select(x => Math.Round(x < 0.1 ? 0.0739 + (meseta - 0.0739) * x / 0.1 : x <= 0.6 ? meseta : meseta * 0.6 / x, 6)).ToArray();
    return (nombre, t, a, null);
}

var funciones = new[]
{
    Espectro("MDOC2015 SX", 302, 0.3114),
    Espectro("MDOC2015 SY", 302, 0.3114),
    Espectro("MDOC2015 SERVICIO", 302, 0.0476),
};

void ModeloConOtraFuncion()
{
    Simulador.Reiniciar();
    Simulador.Funciones["OTRA DEL USUARIO"] = (0.03, new List<(double T, double V)> { (0, 0.1), (1, 0.2), (2, 0.15) });
    Simulador.Funciones["MDOC2015 SX"] = (0.05, new List<(double T, double V)> { (0, 9), (1, 9) });
}

Console.WriteLine("=====================================================================");
Console.WriteLine(" CONEXION Y BLOQUEO");
Console.WriteLine("=====================================================================");

ModeloConOtraFuncion();
Simulador.Bloqueado = true;
using (var cx = new EtabsConnection { Destino = EtabsConnection.ProgramaCsi.Etabs })
{
    cx.Conectar();
    Check("se conecta al ETABS de prueba (por la libreria y su Helper)", cx.Modelo.EndsWith("Prueba espectros.EDB", StringComparison.Ordinal), cx.Modelo);
    Check("ve que el modelo esta bloqueado", EspectrosCsi.Bloqueado(cx) == true);

    // Bloqueado y sin desbloquear: el programa no acepta la tabla y se dice por que.
    var r0 = EspectrosCsi.Enviar(cx, funciones);
    Check("con el modelo bloqueado no se carga nada y se dice por que (el registro de ETABS)",
        r0.All(r => !r.Ok && r.Mensaje.Contains("locked", StringComparison.OrdinalIgnoreCase)) && Simulador.Funciones["MDOC2015 SX"].Puntos.Count == 2,
        string.Join(" | ", r0.Select(r => r.Mensaje)));
    Check("y la edicion de la tabla no queda abierta en ETABS", !Simulador.Editando);

    Check("lo desbloquea", EspectrosCsi.Desbloquear(cx) && !Simulador.Bloqueado);

    Console.WriteLine();
    Console.WriteLine("=====================================================================");
    Console.WriteLine(" CARGA POR LA TABLA (ETABS NO TRAE FuncRS.SetUser)");
    Console.WriteLine("=====================================================================");

    var r1 = EspectrosCsi.Enviar(cx, funciones);
    Check("las tres funciones se cargan", r1.Count == 3 && r1.All(r => r.Ok), string.Join(" | ", r1.Select(r => $"{r.Funcion}: {r.Mensaje}")));
    Check("por la tabla «Functions - Response Spectrum - User Defined», en una sola vez",
        r1.All(r => r.Mensaje.Contains(EspectrosPorTabla.Tabla, StringComparison.Ordinal)) && Simulador.Aplicadas == 1);
    Check("y se comprueban leyendolas de vuelta (302 puntos cada una)",
        r1.All(r => r.Mensaje.Contains("la lee con 302 puntos", StringComparison.Ordinal)), r1[0].Mensaje);
    Check("con sus periodos y ordenadas", funciones.All(f =>
        Simulador.Funciones.TryGetValue(f.Item1, out var g) && g.Puntos.Count == f.Item2.Length
        && g.Puntos.Select(p => p.T).SequenceEqual(f.Item2) && g.Puntos.Select(p => p.V).SequenceEqual(f.Item3)));
    Check("y 5% de amortiguamiento", funciones.All(f => Math.Abs(Simulador.Funciones[f.Item1].Amortiguamiento - 0.05) < 1e-12));
    Check("la funcion que ya existia con el mismo nombre se reemplaza (no se duplica)", Simulador.Funciones["MDOC2015 SX"].Puntos.Count == 302);
    Check("las demas funciones del modelo se quedan como estaban",
        Simulador.Funciones.TryGetValue("OTRA DEL USUARIO", out var otra) && otra.Puntos.Count == 3 && Math.Abs(otra.Amortiguamiento - 0.03) < 1e-12);

    // Otra vez: mismo resultado (no se acumulan renglones).
    var r2 = EspectrosCsi.Enviar(cx, funciones);
    Check("mandarlas otra vez deja lo mismo", r2.All(r => r.Ok) && Simulador.Funciones.Count == 4 && Simulador.Funciones["MDOC2015 SY"].Puntos.Count == 302);
}

Console.WriteLine();
Console.WriteLine("=====================================================================");
Console.WriteLine(" LO QUE PUEDE CAMBIAR ENTRE VERSIONES");
Console.WriteLine("=====================================================================");

ModeloConOtraFuncion();
Simulador.ExigirAmortiguamientoEnCadaRenglon = true;
using (var cx = new EtabsConnection { Destino = EtabsConnection.ProgramaCsi.Etabs })
{
    cx.Conectar();
    var r = EspectrosCsi.Enviar(cx, funciones);
    Check("si el programa escribe el amortiguamiento en cada renglon, se manda igual (a la primera)",
        r.All(x => x.Ok) && Simulador.Aplicadas == 1, string.Join(" | ", r.Select(x => x.Mensaje)));
}

// Un modelo sin funciones de varios puntos no dice como lo quiere: primero en el primer
// renglon y, si no lo acepta, en todos.
Simulador.Reiniciar();
Simulador.ExigirAmortiguamientoEnCadaRenglon = true;
using (var cx = new EtabsConnection { Destino = EtabsConnection.ProgramaCsi.Etabs })
{
    cx.Conectar();
    var r = EspectrosCsi.Enviar(cx, funciones);
    Check("si no se sabe y el programa no lo acepta en el primer renglon, la segunda vuelta lo pone en todos",
        r.All(x => x.Ok) && Simulador.Funciones.Count == 3 && !Simulador.Editando, string.Join(" | ", r.Select(x => x.Mensaje)));
}

Check("se sabe como escribe el programa el amortiguamiento por las funciones que ya tiene",
    EspectrosPorTabla.AmortiguamientoEnCadaRenglon(new[] { "Name", "Period", "Value", "DampRatio", "GUID" },
        new[] { "A", "0", "1", "0.05", "", "A", "1", "2", "", "" }, new EspectrosPorTabla.Columnas(0, 1, 2, 3)) == false
    && EspectrosPorTabla.AmortiguamientoEnCadaRenglon(new[] { "Name", "Period", "Value", "DampRatio", "GUID" },
        new[] { "A", "0", "1", "0.05", "", "A", "1", "2", "0.05", "" }, new EspectrosPorTabla.Columnas(0, 1, 2, 3)) == true
    && EspectrosPorTabla.AmortiguamientoEnCadaRenglon(new[] { "Name", "Period", "Value", "DampRatio", "GUID" },
        Array.Empty<string>(), new EspectrosPorTabla.Columnas(0, 1, 2, 3)) is null);

ModeloConOtraFuncion();
Simulador.NombreDeLaTabla = "Functions - Response Spectrum - User";
using (var cx = new EtabsConnection { Destino = EtabsConnection.ProgramaCsi.Etabs })
{
    cx.Conectar();
    var r = EspectrosCsi.Enviar(cx, funciones);
    Check("si la tabla se llama distinto, se busca entre las del programa", r.All(x => x.Ok && x.Mensaje.Contains("«Functions - Response Spectrum - User»", StringComparison.Ordinal)),
        string.Join(" | ", r.Select(x => x.Mensaje)));
}

Simulador.Reiniciar();
using (var cx = new EtabsConnection { Destino = EtabsConnection.ProgramaCsi.Etabs })
{
    cx.Conectar();
    var r = EspectrosCsi.Enviar(cx, funciones.Take(1));
    Check("en un modelo sin funciones del usuario tambien entra", r.Single().Ok && Simulador.Funciones.Count == 1, r.Single().Mensaje);
}

Console.WriteLine();
Console.WriteLine("=====================================================================");
Console.WriteLine(" LOS RENGLONES DE LA TABLA");
Console.WriteLine("=====================================================================");

var campos = new[] { "Name", "Period", "Value", "DampRatio", "GUID" };
var col = EspectrosPorTabla.Buscar(campos);
Check("ubica nombre, periodo, valor y amortiguamiento por el nombre del campo", col == new EspectrosPorTabla.Columnas(0, 1, 2, 3));
Check("y con otros nombres (SAP2000: Accel, FuncDamp)", EspectrosPorTabla.Buscar(new[] { "Name", "Period", "Accel", "FuncDamp" }) == new EspectrosPorTabla.Columnas(0, 1, 2, 3));
Check("sin periodo no hay tabla que usar", EspectrosPorTabla.Buscar(new[] { "Name", "Value" }) is null);

// Un renglon sin nombre es de la funcion del renglon anterior.
var existentes = new[]
{
    "A", "0", "1", "0.05", "{a}",
    "", "1", "2", "", "",
    "B", "0", "3", "0.05", "{b}",
    "", "1", "4", "", "",
};
var nuevas = new[] { ("A", new[] { 0.0, 0.5, 1.25 }, new[] { 0.1, 0.2, 0.000012 }) };
var datos = EspectrosPorTabla.Combinar(campos, existentes, col!, nuevas, 0.05, false, out var renglones);
Check("quita todos los renglones de la funcion que se reemplaza, aunque no traigan nombre", renglones == 5 && datos.Length == 25
    && datos.Take(10).SequenceEqual(existentes.Skip(10)), string.Join(",", datos));
Check("las nuevas: nombre en cada renglon, amortiguamiento en el primero y GUID vacio",
    datos.Skip(10).SequenceEqual(new[] { "A", "0", "0.1", "0.05", "", "A", "0.5", "0.2", "", "", "A", "1.25", "0.000012", "", "" }),
    string.Join(",", datos.Skip(10)));
var datos2 = EspectrosPorTabla.Combinar(campos, Array.Empty<string>(), col!, nuevas, 0.05, true, out _);
Check("o en todos, si se pide", datos2.Where((_, i) => i % 5 == 3).All(x => x == "0.05"));
Check("los numeros con punto y sin exponente", EspectrosPorTabla.Numero(1.0 / 3) == "0.333333333333" && EspectrosPorTabla.Numero(1.2e-5) == "0.000012");

Console.WriteLine();
Console.WriteLine("=====================================================================");
Console.WriteLine(fallos == 0 ? " RESULTADO: todo bien" : $" RESULTADO: {fallos} fallaron");
Console.WriteLine("=====================================================================");
return fallos == 0 ? 0 : 1;
