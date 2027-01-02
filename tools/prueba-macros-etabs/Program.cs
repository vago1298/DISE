using System.Globalization;
using CadLink.Etabs;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Macros;
using ETABSv1;

// ============================================================================
//  LAS MACROS DE ETABS, CORRIDAS POR CADLINK CONTRA UN ETABS DE PRUEBA
// ============================================================================

var fallas = new List<string>();
var bien = 0;

void Check(string que, bool ok, string detalle = "")
{
    if (ok)
    {
        bien++;
        Console.WriteLine("  OK    " + que);
    }
    else
    {
        fallas.Add(que + (detalle.Length > 0 ? " — " + detalle : string.Empty));
        Console.WriteLine("  FALLA " + que + (detalle.Length > 0 ? " — " + detalle : string.Empty));
    }
}

EtabsAssembly.RutaConfigurada = Path.Combine(AppContext.BaseDirectory, "ETABSv1.dll");

var raiz = new DirectoryInfo(AppContext.BaseDirectory);

while (raiz is not null && !Directory.Exists(Path.Combine(raiz.FullName, "client", "src", "CadLink.Memorias")))
{
    raiz = raiz.Parent;
}

var hojas = Path.Combine(raiz!.FullName, "client", "src", "CadLink.App", "Plantillas", "Hojas");
var salida = Path.Combine(Path.GetTempPath(), "prueba-macros-etabs");
Directory.CreateDirectory(salida);

// Una o varias secciones nada mas (la maquina se queda sin memoria con todas juntas):
//   dotnet run --no-build -- solo niveles espectros trabes muros columnas zapatas acero vigahss mampo conexion modos desplazamientos modo cargas sinexcel inventario fluidez ordenamiento pisos
//   (ronda 27: «losas» va con «desplazamientos»; sola: solo losas)
//   (ronda 28: «cargas28», el «SINCRONIZAR CON ETABS» del análisis de cargas de las NTC 2023, va con «cargas»)
//   (mampo tambien por partes: mampo1 mampo2 mampo3)
var solo = args.Length > 1 && args[0] == "solo" ? new HashSet<string>(args.Skip(1), StringComparer.OrdinalIgnoreCase) : null;
bool Toca(string seccion) => solo is null || solo.Contains(seccion);

// Solo lo de los botones que antes iban a Excel (SinExcel.cs):   dotnet run --no-build -- sin-excel
if (args.Length > 0 && args[0] == "sin-excel")
{
    PruebaSinExcel.Todo(hojas, salida, Check);
    Console.WriteLine();
    Console.WriteLine(fallas.Count == 0 ? $" RESULTADO: todo bien ({bien})" : $" FALLARON {fallas.Count}:\n" + string.Join("\n", fallas.Select(f => "  - " + f)));
    return fallas.Count == 0 ? 0 : 1;
}

// Cuanto tardan las macros con modelos de tamaño real y que le piden al hilo de la ventana (Fluidez.cs):
//   dotnet run --no-build -- fluidez [mampo todo trabes] [--piers 350] [--niveles 10] [--barras 1500]
if (args.Length > 0 && args[0] == "fluidez")
{
    return PruebaFluidez.Correr(hojas, salida, args);
}

// Cuantos pisos leen y escriben las macros del libro de sismo con un modelo de N pisos (Pisos.cs):
//   dotnet run --no-build -- pisos-volcar 3 7 10 15
if (args.Length > 0 && args[0] == "pisos-volcar")
{
    return PruebaPisos.Volcar(hojas, salida, args.Skip(1).Select(a => int.Parse(a, CultureInfo.InvariantCulture)).DefaultIfEmpty(7));
}

// El inventario solo: cada boton de cada libro, si CadLink lo corre completo sin Excel (Inventario.cs).
//   dotnet run --no-build -- inventario ["parte del nombre del libro"]
if (args.Length > 0 && args[0] == "inventario")
{
    var inv = Inventario.Hacer(hojas, salida, args.Length > 1 ? args[1] : null, Console.Out);
    var faltan = inv.Count(r => !r.EnCadLink);
    Console.WriteLine();
    Console.WriteLine($" INVENTARIO: {inv.Count - faltan} de {inv.Count} botones corren en CadLink sin Excel · tabla en {Path.Combine(salida, "inventario.md")}");
    return faltan == 0 ? 0 : 1;
}

// El «modelo»: tres pisos y sus masas (tonf·s²/m).
void Modelo()
{
    Simulador.Reiniciar();
    Simulador.Pisos.Add(("PB", 3.2, 3.2));
    Simulador.Pisos.Add(("N1", 6.1, 2.9));
    Simulador.Pisos.Add(("AZOTEA", 9.0, 2.9));
    Simulador.Masas["PB"] = 12.5;
    Simulador.Masas["N1"] = 11.0;
    Simulador.Masas["AZOTEA"] = 6.25;
    Simulador.Unidades = eUnits.kN_m_C;
}

if (Toca("niveles"))
foreach (var libro in new[] { "ZAPATA_CORRIDA_NTC2023.xlsm", "LOSA DE CIMENTACION NTC2023.xlsm" })
{
    Console.WriteLine($"[{libro}] LlenarNivelesETABS");
    Modelo();
    var copia = Path.Combine(salida, libro);
    File.Copy(Path.Combine(hojas, libro), copia, overwrite: true);
    var calc = LibroCalculo.Abrir(copia);
    var fmt = LibroConFormato.Abrir(copia);
    var macros = MacrosDelLibro.Leer(copia);
    Check("la macro se puede correr en CadLink", macros.Revisar("LlenarNivelesETABS") is null, macros.Revisar("LlenarNivelesETABS") ?? string.Empty);
    var host = new Anfitrion();
    var r = macros.Correr("LlenarNivelesETABS", calc, fmt, copia, host, "MOMENTO DE VOLTEO");
    Check($"la macro terminó ({r.Estado}, {r.Pasos} instrucciones, {r.Tiempo.TotalSeconds:0.00} s)", r.Estado == EstadoMacro.Terminada, $"{r.Mensaje} en {r.Donde} · {string.Join(" / ", host.Bitacora.TakeLast(4))}");
    Check("dijo lo mismo que en Excel: «Niveles exportados: 3»", host.Mensajes.Any(m => m.StartsWith("Niveles exportados: 3", StringComparison.Ordinal)), string.Join(" | ", host.Mensajes));
    Check("las unidades de ETABS quedaron como estaban (kN, m)", Simulador.Unidades == eUnits.kN_m_C, Simulador.Unidades.ToString());

    // niv_ini: nombre, peso W = masa·g (3 decimales) y altura, de arriba hacia abajo.
    var formula = calc.NombresDefinidosParaPrueba().First(n => n.Nombre == "niv_ini").Formula;
    var (hoja, fila, col) = Celda(formula);
    string V(int df, int dc) => calc.Valor(hoja, fila + df, col + dc) is { } v ? Convert.ToString(v, CultureInfo.InvariantCulture) ?? string.Empty : "(vacía)";
    Check($"niv_ini ({formula}) = AZOTEA, {V(0, 1)}, {V(0, 2)}", V(0, 0) == "AZOTEA" && V(0, 1) == Math.Round(6.25 * 9.80665, 3).ToString("R", CultureInfo.InvariantCulture) && V(0, 2) == "2.9");
    Check($"segundo nivel = {V(1, 0)}, {V(1, 1)}, {V(1, 2)}", V(1, 0) == "N1" && V(1, 1) == Math.Round(11.0 * 9.80665, 3).ToString("R", CultureInfo.InvariantCulture) && V(1, 2) == "2.9");
    Check($"tercer nivel = {V(2, 0)}, {V(2, 1)}, {V(2, 2)}", V(2, 0) == "PB" && V(2, 2) == "3.2");
    Check($"lo que sobraba de la tabla se borró (cuarto renglón: {V(3, 0)})", V(3, 0) == "(vacía)");

    calc.Guardar(copia);
    var otra = LibroCalculo.Abrir(copia);
    Check("guardado: el libro se vuelve a abrir con los niveles de ETABS", Convert.ToString(otra.Valor(hoja, fila, col), CultureInfo.InvariantCulture) == "AZOTEA");
}

// ---------------------------------------------------------------- espectros
// La macro del libro de sismo (Mandar_Espectros_ETABS_SAP, la del boton de DATOS): se conecta
// con el Helper, ETABS no trae SetUser ni SetFromFile y las funciones entran por la tabla.
if (Toca("espectros"))
foreach (var bloqueado in new[] { false, true })
{
    Console.WriteLine($"[sismo] Mandar_Espectros_ETABS_SAP con el modelo {(bloqueado ? "bloqueado (contesta Sí a desbloquear)" : "sin bloquear")}");
    Modelo();
    Simulador.Bloqueado = bloqueado;
    Simulador.Funciones["OTRA"] = (0.05, new List<(double T, double V)> { (0, 0.1), (1, 0.2) });
    Directory.CreateDirectory(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolderOption.DoNotVerify));
    const string libroSismo = "1. ANALISIS SISMICO DINAMICO.xlsm";
    var copia = Path.Combine(salida, libroSismo);
    File.Copy(Path.Combine(hojas, libroSismo), copia, overwrite: true);
    var calc = LibroCalculo.Abrir(copia);
    var fmt = LibroConFormato.Abrir(copia);
    var macros = MacrosDelLibro.Leer(copia);
    var host = new Anfitrion();
    var r = macros.Correr("Mandar_Espectros_ETABS_SAP", calc, fmt, copia, host, "DATOS");
    var resumen = string.Join(" | ", host.Mensajes).Replace("\r\n", " / ");
    Check($"la macro terminó ({r.Estado}, {r.Pasos} instrucciones, {r.Tiempo.TotalSeconds:0.0} s)", r.Estado == EstadoMacro.Terminada, $"{r.Mensaje} en {r.Donde}");

    foreach (var f in new[] { "MDOC2015 SX", "MDOC2015 SY", "MDOC2015 SERVICIO" })
    {
        Check($"«{f}» quedó en ETABS ({(Simulador.Funciones.TryGetValue(f, out var x) ? x.Puntos.Count : 0)} puntos, amortiguamiento {(Simulador.Funciones.TryGetValue(f, out var y) ? y.Amortiguamiento : 0)})",
            Simulador.Funciones.TryGetValue(f, out var z) && z.Puntos.Count > 100 && Math.Abs(z.Amortiguamiento - 0.05) < 1e-9);
    }

    Check("las demás funciones del modelo se quedaron («OTRA»)", Simulador.Funciones.ContainsKey("OTRA"));

    // Los valores: los del rango SISMOX del libro (periodo y ordenada en g).
    var sx = Simulador.Funciones.TryGetValue("MDOC2015 SX", out var fsx) ? fsx.Puntos : new List<(double T, double V)>();
    var rango = calc.NombresDefinidosParaPrueba().First(n => n.Nombre.Equals("SISMOX", StringComparison.OrdinalIgnoreCase)).Formula;
    Check($"los valores son los del rango SISMOX del libro ({rango}): T={sx.ElementAtOrDefault(10).T:0.###}, a={sx.ElementAtOrDefault(10).V:0.####}",
        sx.Count > 10 && sx[10].V > 0 && sx.Zip(sx.Skip(1)).All(p => p.Second.T > p.First.T));
    Check("el cuadro dice que se cargaron por la tabla de funciones", resumen.Contains("cargada por la tabla de funciones", StringComparison.Ordinal), resumen);

    if (bloqueado)
    {
        Check("preguntó antes de desbloquear el modelo, y lo desbloqueó", host.Mensajes.Any(m => m.Contains("BLOQUEADO", StringComparison.Ordinal)) && !Simulador.Bloqueado, resumen);
    }
}

// ---------------------------------------------------------------- trabes
// Los botones que CadLink le agrega al libro de trabes: leer del modelo todas las trabes de
// concreto y calcularlas todas con la hoja TRABE (Trabes.cs).
if (Toca("trabes")) PruebaTrabes.Todo(hojas, salida, Check);

// Los botones de diseñar: DISEÑAR TODAS LAS TRABES, DISEÑAR TRABE y AGREGAR TRABE, con ETABS y con SAP2000
// (DisenoDeTrabes.cs).
PruebaDisenoDeTrabes.Todo(hojas, salida, Check);

// ---------------------------------------------------------------- muros de concreto
// Los botones que CadLink le agrega al libro MUROS DE CONCRETO ARMADO - NTC 2023 (un .xlsx sin
// macros): leer del modelo todos los muros de concreto (piers) y calcularlos todos con MURO (Muros.cs).
if (Toca("muros")) PruebaMuros.Todo(hojas, salida, Check);

// ---------------------------------------------------------------- columnas de concreto
// Los botones que CadLink le agrega al libro COLUMNAS DE CONCRETO - NTC 2023 (un .xlsx sin macros): leer
// del modelo todas las columnas de concreto y calcularlas todas con COLUMNA (Columnas.cs).
if (Toca("columnas")) PruebaColumnas.Todo(hojas, salida, Check);

// ---------------------------------------------------------------- zapatas aisladas
// Los botones que CadLink le agrega al libro ZAPATA AISLADA - NTC 2023 (un .xlsx sin macros): leer del
// modelo los apoyos de todas las columnas de concreto con sus reacciones y calcular todas las zapatas con
// ZAPATA AISLADA y COMBINACIONES (Zapatas.cs).
if (Toca("zapatas")) PruebaZapatas.Todo(hojas, salida, Check);

// ---------------------------------------------------------------- vigas de acero
// Los botones que CadLink le agrega al libro Conexiones de Acero: leer del modelo todas las vigas de
// acero y calcularlas todas con REVISION DE VIGAS (Acero.cs).
if (Toca("acero")) PruebaAcero.Todo(hojas, salida, Check);

// ---------------------------------------------------------------- vigas HSS
// La macro de ETABS del libro VIGA HSS - NTC 2023 que subió el usuario («LEER VIGAS DE ETABS (LO MÁS
// CRÍTICO)»), sin tocarla, corrida por el intérprete de CadLink (VigaHss.cs).
if (Toca("vigahss")) PruebaVigaHss.Todo(hojas, salida, Check);

// ---------------------------------------------------------------- Rev. Muros.Mampo
// Las macros de ETABS del libro de la empresa (longitud de muros y elementos mecánicos del grupo B),
// sin tocarlas, corridas por el intérprete de CadLink (Mampo.cs).
if (Toca("mampo")) PruebaMampo.Todo(hojas, salida, Check);

// Por partes: solo mampo1, mampo2 o mampo3 (PruebaMampo.Parte).
foreach (var parte in new[] { 1, 2, 3 })
{
    if (solo?.Contains("mampo" + parte) == true)
    {
        PruebaMampo.Parte(parte, hojas, salida, Check);
    }
}

// ---------------------------------------------------------------- la conexion
// La secuencia de conexion de STRUCTURAL DESIGN, para los lectores y para las macros, con ETABS y
// SAP2000 de prueba y lo de Windows puesto por la prueba (Conexion.cs).
if (Toca("conexion")) PruebaConexion.Todo(hojas, salida, Check);

// ---------------------------------------------------------------- modos de vibrar
// MODOS DE VIBRACION: la extraccion de ETABS del libro y la de SAP2000 de CadLink, con la misma
// forma en MODOS y _DATOS (Modos.cs).
if (Toca("modos")) PruebaModos.Todo(hojas, salida, Check);

// 2.1.2 de la memoria (ronda 26): los patrones, los casos y las combinaciones de SAP2000 (Cargas26.cs).
if (Toca("modos")) PruebaCargas26.Todo(Check);

// ---------------------------------------------------------------- desplazamientos horizontales (ronda 22)
// «Leer desplazamientos de ETABS / SAP2000» de la vista de DESPLAZAMIENTOS HORIZONTALES: SERVICIO X/Y y SX_DIN/SY_DIN, sus
// envolventes, los nombres, las fallas de la API y lo guardado en la parte de CadLink (Desplazamientos.cs).
if (Toca("desplazamientos")) PruebaDesplazamientos.Todo(hojas, salida, Check);

// ---------------------------------------------------------------- losas de ETABS y SAP2000 (ronda 27)
// «Leer de ETABS / SAP2000» de la losa en dos direcciones y de la nervada: las losas, sus propiedades, sus cargas (patrones y Shell
// Uniform Load Sets), sus apoyos y lo que diseña la vista (Losas.cs). Va con «desplazamientos» (su grupo) o sola con «losas».
if (Toca("desplazamientos") || Toca("losas")) PruebaLosas.Todo(hojas, salida, Check);

// ---------------------------------------------------------------- el modo de conexion
// «ETABS 21» (ETABSv1.dll y SAP2000v1.dll, por omision) o «ETABS 22+» (CSiAPIv1.dll, la libreria comun
// de CSI), para los lectores y las macros, con la del otro modo de respaldo (ModoDeConexion.cs).
if (Toca("modo")) PruebaModoDeConexion.Todo(hojas, salida, Check);

// ---------------------------------------------------------------- el libro de cargas
// «SINCRONIZAR CON ETABS» de 2. ANALISIS DE CARGAS («se queda congelado ahi»): la sincronizacion completa, «Cancelar»,
// el modelo bloqueado y un ETABS que tarda o no contesta, con las llamadas a ETABS con reloj (Cargas.cs).
if (Toca("cargas")) PruebaCargas.Todo(hojas, salida, Check);

// Ronda 28: el mismo botón en el análisis de cargas de las NTC 2023 (CadLinkCargas.bas: los Load Sets con CM_, CVMAX_ y CVINST_), que
// queda como el único análisis de cargas del panel (Cargas28.cs). Con «cargas» o sola con «cargas28».
if (Toca("cargas") || Toca("cargas28")) PruebaCargas28.Todo(hojas, salida, Check);

// ---------------------------------------------------------------- sin Excel
// Lo que antes mandaba los botones a Excel (hojas nuevas, copiadas y borradas, formato condicional, graficas,
// renglones, capturas a Word), hecho por CadLink y guardado como Excel (SinExcel.cs), y el inventario: todos los
// botones de todos los libros corren en CadLink (Inventario.cs).
if (Toca("sinexcel")) PruebaSinExcel.Todo(hojas, salida, Check);
if (Toca("inventario")) Inventario.Todo(hojas, salida, Check);

// ---------------------------------------------------------------- que las macros no traben la app
// Guardar lo que deja una macro sin reescribir lo que quedo igual, los renglones sin expresiones regulares, los estilos nuevos y
// lo que lee la barra de estado de la App mientras corre un boton (Fluidez.cs). Las mediciones: «dotnet run -- fluidez».
if (Toca("fluidez")) PruebaFluidez.Todo(hojas, salida, Check);

// ---------------------------------------------------------------- ronda 10: el ordenamiento de Rev. Muros y los pisos
// El ordenamiento por mezcla de las macros de Rev. Muros.Mampo da el mismo orden que el de burbuja (Ordenamiento.cs).
if (Toca("ordenamiento")) PruebaOrdenamiento.Todo(hojas, salida, Check);

// Los botones del libro de sismo con modelos de 3, 7, 10 y 15 pisos: cuántos niveles escriben y cuántos se ven, y el cuadro
// «Confirmar» de las irregularidades, que CadLink contesta solo (Pisos.cs).
if (Toca("pisos")) PruebaPisos.Todo(hojas, salida, Check);

Console.WriteLine();
Console.WriteLine(new string('=', 60));
Console.WriteLine(fallas.Count == 0 ? $" RESULTADO: todo bien ({bien})" : $" FALLARON {fallas.Count}:\n" + string.Join("\n", fallas.Select(f => "  - " + f)));
return fallas.Count == 0 ? 0 : 1;

static (string Hoja, int Fila, int Columna) Celda(string formula)
{
    var t = formula.TrimStart('=');
    var bang = t.LastIndexOf('!');
    var hoja = t[..bang].Trim('\'');
    LibroConFormato.Referencia(t[(bang + 1)..].Replace("$", string.Empty), out var f, out var c);
    return (hoja, f, c);
}

/// <summary>El anfitrion de la prueba: los cuadros se anotan; ETABS por ObjetosCsi, como en la app.</summary>
internal sealed class Anfitrion : IAnfitrionVba
{
    public List<string> Mensajes { get; } = new();

    public List<string> Bitacora { get; } = new();

    public int Mensaje(string texto, int botones, string titulo)
    {
        Mensajes.Add(texto);
        return (botones & 7) is 3 or 4 ? 6 : 1;
    }

    public string? Pedir(string texto, string titulo, string porOmision) => porOmision;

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

    // Como la App: al terminar cada macro, ETABS y SAP2000 vuelven a sus unidades.
    public void AlTerminar() => ObjetosCsi.AlTerminarLaMacro(Bitacora.Add);
}
