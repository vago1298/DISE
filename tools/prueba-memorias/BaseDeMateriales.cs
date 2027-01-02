using System.Globalization;
using System.Text.Json;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Excel;
using CadLink.Memorias.Proyecto;
using CadLink.Memorias.Salida;

namespace CadLink.Pruebas;

// ============================================================================
//  LA BASE DE MATERIALES DEL LIBRO DE CARGAS (seccion 16)
//
//  Lo que pidio el usuario: una base con las tablas 1.A y 1.B de la NTC-CyA 2023 de la que se tome el material
//  de cada capa (el valor mas desfavorable si hay dos), que se pueda editar y que lo que agregue le sirva en sus
//  proyectos siguientes. El libro lo escribe tools/cargas_base_materiales.py; lo demas, CadLink.Memorias/Proyecto/
//  BaseDeMateriales.cs. Aqui:
//    1. la base completa contra la tabla transcrita (tools/datos/materiales-ntc-cya.csv) y su valor de diseño;
//    2. el peso de una capa de cada tipo en ANALISIS (t/m³, kg/m², «por cada x cm»), lo escrito a mano, lo de
//       MATERIALES (que manda) y el ejemplo del libro igual que antes;
//    3. la lista del material en ANALISIS: los de MATERIALES, los tuyos y los de la NTC, sin vacios ni repetidos,
//       y un material agregado que aparece en ella y pesa lo suyo;
//    4. tu archivo de materiales: escribirlo, leerlo, ponerlo en un libro, lo que va del libro al archivo, los
//       valores distintos, lo que se borra, lo que no cabe y un archivo dañado;
//    5. el libro sigue saliendo en la memoria (con sus hojas de antes, sin la base).
// ============================================================================

internal static class PruebaBaseDeMateriales
{
    private const string Libro = "2. ANALISIS DE CARGAS.xlsm";
    private const string Base = BaseDeMateriales.Hoja;
    private const string Ana = "ANALISIS";

    // CARGAS!I y J (CM total y CM ETABS, kg/m²) de los usos del ejemplo, como los guardó Excel en el libro de la empresa antes de la base.
    private static readonly (int Fila, double Total, double Etabs)[] Excel =
    {
        (9, 581.5, 341.5), (10, 426.0, 186.0), (11, 342.25, 102.25), (12, 733.0, 493.0), (13, 619.9737851662404, 379.9737851662404), (14, 435.175, 147.175),
        (15, 407.25, 167.25), (16, 780.175, 492.17499999999995), (17, 388.0, 148.0), (18, 495.175, 207.175), (19, 411.0, 171.0), (20, 609.588, 499.58799999999997),
        (21, 405.675, 285.675), (22, 409.25, 289.25), (23, 608.175, 488.17499999999995), (24, 454.2312030075188, 334.2312030075188), (25, 408.1, 288.1),
        (26, 317.53999999999996, 197.53999999999996), (27, 317.53999999999996, 197.53999999999996), (28, 317.53999999999996, 197.53999999999996),
        (29, 294.53999999999996, 174.53999999999996), (30, 349.5212030075188, 229.5212030075188), (31, 204.91, 84.91), (32, 320.90999999999997, 200.90999999999997),
        (33, 60.0, 60.0), (34, 129.0, 129.0), (35, 97.86, 97.86), (36, 198.0, 198.0), (37, 142.56, 142.56), (38, 198.0, 198.0),
    };

    private static Action<string, bool, string> _check = (_, _, _) => { };

    private static void Check(string que, bool ok, string detalle = "") => _check(que, ok, detalle);

    public static void Todo(string hojas, string csv, string salida, Action<string, bool, string> comprobar)
    {
        _check = comprobar;
        Directory.CreateDirectory(salida);
        var plantilla = Path.Combine(hojas, Libro);
        LaBaseContraLaTabla(plantilla, csv);
        EnLaVista(plantilla);
        LasCapas(plantilla, salida);
        LaLista(plantilla, salida);
        TuArchivo(plantilla, salida);
        EnLaMemoria(hojas, salida);
    }

    private static double N(object? v) => v switch
    {
        double d => d,
        string s when double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) => x,
        _ => double.NaN,
    };

    private static string T(object? v) => Convert.ToString(v, CultureInfo.InvariantCulture) ?? string.Empty;

    private static bool Cerca(double a, double b) => Math.Abs(a - b) <= 1e-6 * Math.Max(1, Math.Abs(b));

    private static string Copia(string plantilla, string salida, string nombre)
    {
        var copia = Path.Combine(salida, nombre);
        File.Copy(plantilla, copia, overwrite: true);
        return copia;
    }

    // ------------------------------------------------------------------ 1. la base contra la tabla

    private static void LaBaseContraLaTabla(string plantilla, string csv)
    {
        Console.WriteLine($"  [{Libro}] la base contra la tabla transcrita de la NTC-CyA 2023");
        var libro = LibroCalculo.Abrir(plantilla);
        Check("el libro de cargas trae su base (CARGAS, ANALISIS, MATERIALES y BASE DE MATERIALES) y CadLink lo calcula todo",
            BaseDeMateriales.EsLibroDeCargas(libro) && libro.CalculaTodo, string.Join(", ", libro.NoSoportadas));

        var tabla = File.ReadAllLines(csv).Skip(1).Where(l => l.Trim().Length > 0).Select(l => l.Split(';')).ToList();
        var norma = BaseDeMateriales.DeLaNorma(libro);
        Check($"la NTC en la hoja: {norma.Count} materiales, los {tabla.Count} de la tabla (1.A: {tabla.Count(t => t[0] == "1.A")}, 1.B: {tabla.Count(t => t[0] == "1.B")})",
            norma.Count == tabla.Count && tabla.Count == 195);

        var malos = new List<string>();
        double? Num(string s) => s.Trim().Length == 0 ? null : double.Parse(s, CultureInfo.InvariantCulture);

        for (var i = 0; i < Math.Min(norma.Count, tabla.Count); i++)
        {
            var (fila, m) = norma[i];
            var t = tabla[i];
            var unidad = t[4] == "t/m3" ? "t/m³" : "kg/m²";
            var fuente = T(libro.Valor(Base, fila, 13));

            if (m.Nombre != t[3] || m.Grupo != t[1] || m.Subgrupo != t[2] || m.Unidad != unidad || m.Minimo != Num(t[5]) || m.Maximo != Num(t[6])
                || m.PorCadaCm != Num(t[7]) || fuente != "NTC-CyA 2023, tabla " + t[0])
            {
                malos.Add($"fila {fila}: {m} / {fuente} ≠ {string.Join(";", t)}");
            }
        }

        Check("cada renglón como la tabla: nombre, grupo, subgrupo, unidad, mínimo, máximo, «por cada x cm» y la fuente", malos.Count == 0, string.Join(" | ", malos.Take(4)));

        // El valor de diseño es el máximo (el más desfavorable para la carga muerta) y la hoja calcula lo mismo que el código.
        var distintos = new List<string>();

        foreach (var (fila, m) in norma)
        {
            var i = N(libro.Valor(Base, fila, 9));
            var j = T(libro.Valor(Base, fila, 10));
            var k = libro.Valor(Base, fila, 11);
            var l = libro.Valor(Base, fila, 12);

            if (!Cerca(i, Math.Max(m.Minimo ?? 0, m.Maximo ?? 0)) || j != m.Tipo || (m.PesoVolumetrico() is { } g ? !Cerca(N(k), g) : T(k).Length > 0)
                || (m.CargaFija() is { } q ? !Cerca(N(l), q) : T(l).Length > 0))
            {
                distintos.Add($"{m.Nombre}: {i} {j} {T(k)} {T(l)}");
            }
        }

        Check("el valor de diseño de cada uno es el máximo de la tabla, y su tipo, peso volumétrico y carga salen como en el código", distintos.Count == 0,
            string.Join(" | ", distintos.Take(4)));
        var granito = norma.First(n => n.Material.Nombre == "Granito");
        Check($"por ejemplo, Granito (2.4 a 3.2 t/m³): {T(libro.Valor(Base, granito.Fila, 9))} t/m³ de diseño, {T(libro.Valor(Base, granito.Fila, 11))} kg/m³ en ANALISIS",
            Cerca(N(libro.Valor(Base, granito.Fila, 9)), 3.2) && Cerca(N(libro.Valor(Base, granito.Fila, 11)), 3200));
        var azulejo = norma.First(n => n.Material.Nombre == "Azulejo");
        Check($"los «Recubrimientos» de la 1.A son kg/m²: Azulejo (10 a 15) es CARGA FIJA de {T(libro.Valor(Base, azulejo.Fila, 12))} kg/m², y la hoja lo dice",
            T(libro.Valor(Base, azulejo.Fila, 10)) == "CARGA FIJA" && Cerca(N(libro.Valor(Base, azulejo.Fila, 12)), 15)
            && T(libro.Valor(Base, 4, 2)).Contains("Recubrimientos", StringComparison.Ordinal) && T(libro.Valor(Base, 4, 2)).Contains("kg/m²", StringComparison.Ordinal));
        var relleno = norma.First(n => n.Material.Nombre == "Relleno de concreto normal");
        Check($"«por cada 2.54 cm»: Relleno de concreto normal (60 kg/m² por cada 2.54 cm) sale como {T(libro.Valor(Base, relleno.Fila, 11))} kg/m³ (60 × 100 / 2.54)",
            T(libro.Valor(Base, relleno.Fila, 10)) == "ESPESOR" && Cerca(N(libro.Valor(Base, relleno.Fila, 11)), 6000 / 2.54));
        Check("la nota del valor de diseño dice que la NTC-CyA pide el mínimo probable cuando una carga muerta menor es más desfavorable (volteo, flotación)",
            T(libro.Valor(Base, 3, 3)) == "MÁXIMO" && T(libro.Valor(Base, 3, 4)).Contains("mínimo probable", StringComparison.Ordinal)
            && T(libro.Valor(Base, 3, 4)).Contains("volteo", StringComparison.Ordinal) && T(libro.Valor(Base, 3, 4)).Contains("flotación", StringComparison.Ordinal));

        // «MÍNIMO»: todos con su mínimo (para revisar volteo o flotación).
        libro.Escribir(Base, 3, 3, "MÍNIMO", out _);
        Check($"con «MÍNIMO» el valor de diseño es el mínimo: Granito {T(libro.Valor(Base, granito.Fila, 9))} t/m³ = {T(libro.Valor(Base, granito.Fila, 11))} kg/m³",
            Cerca(N(libro.Valor(Base, granito.Fila, 9)), 2.4) && Cerca(N(libro.Valor(Base, granito.Fila, 11)), 2400) && Cerca(granito.Material.PesoVolumetrico(minimo: true)!.Value, 2400));
        Check($"TUS MATERIALES: {BaseDeMateriales.RenglonesTuyos(libro).Count} renglones vacíos para los tuyos", BaseDeMateriales.RenglonesTuyos(libro) is { Count: >= 100 } r && r.All(x => x.Material is null));
    }

    // ------------------------------------------------------------------ 1b. la base en la vista de CadLink

    /// <summary>
    /// La hoja como la pinta CadLink (la vista como app): cada material de la NTC y cada renglón tuyo en una tabla.
    /// Un renglón con un texto de más de 80 letras sale suelto, como formulario (AppDeHoja.EsDeTabla): por eso los
    /// nombres de la NTC van cortos (los de bloque de concreto, «…de 15 cm, 1 680 kg/m3, refuerzo a cada 122 cm (48")»).
    /// </summary>
    private static void EnLaVista(string plantilla)
    {
        var calc = LibroCalculo.Abrir(plantilla);
        var app = AppDeHoja.Armar(calc, LibroConFormato.Abrir(plantilla), BaseDeMateriales.Hoja, Libro);
        var partes = app.Bloques.SelectMany(b => b.Partes).ToList();
        var enTablas = partes.OfType<TablaApp>().Sum(t => t.Filas.Count);
        var norma = BaseDeMateriales.DeLaNorma(calc);
        var esperadas = norma.Count + BaseDeMateriales.RenglonesTuyos(calc).Count;
        var primera = norma.Min(n => n.Fila);
        var sueltos = partes.OfType<RenglonApp>().Where(r => r.Fila >= primera).Select(r => r.Fila.ToString(CultureInfo.InvariantCulture)).ToList();
        var nombres = partes.OfType<TablaApp>().SelectMany(t => t.Filas).Select(f => f.FirstOrDefault()).OfType<string>().ToList();
        var lista = string.Join(", ", sueltos.Take(6));
        Check($"en CadLink la base se ve en tablas: los {esperadas} renglones (NTC y tuyos) en {partes.OfType<TablaApp>().Count()} tablas, ninguno suelto como formulario",
            enTablas == esperadas && sueltos.Count == 0, $"{enTablas} en tablas; sueltos: {lista}");
        Check("y los nombres de la NTC se ven como texto (lo que se escribe son la unidad, el mínimo, el máximo y el «por cada x cm»)",
            nombres.Contains("Basalto") && nombres.Contains("Muro de bloque de concreto de 15 cm, 1 680 kg/m3, refuerzo a cada 122 cm (48\")"),
            $"{nombres.Count} nombres como texto");
    }

    // ------------------------------------------------------------------ 2. las capas en ANALISIS

    private static void LasCapas(string plantilla, string salida)
    {
        Console.WriteLine($"  [{Libro}] el peso de cada capa en ANALISIS, tomado de la base");
        var antes = LibroCalculo.Abrir(plantilla);
        var copia = Copia(plantilla, salida, "cargas-capas.xlsm");
        var libro = LibroCalculo.Abrir(copia);
        double F(int fila) => N(libro.Valor(Ana, fila, 6));
        var cm0 = N(libro.Valor("CARGAS", 9, 9));
        var etabs0 = N(libro.Valor("CARGAS", 9, 10));

        // El bloque 1 (Escaleras, renglones 6 a 15): los renglones 13 a 15 están vacíos.
        var ok = libro.Escribir(Ana, 13, 2, "Basalto", out var e1) & libro.Escribir(Ana, 13, 3, "0.05", out _)
                 & libro.Escribir(Ana, 14, 2, "Azulejo", out _) & libro.Escribir(Ana, 15, 2, "Relleno de concreto ligero", out _)
                 & libro.Escribir(Ana, 15, 3, "0.0254", out _);
        Check($"t/m³: Basalto (2.35 a 2.6) de 5 cm = {F(13)} kg/m² (0.05 × 2 600), tipo {T(libro.Valor(Ana, 13, 8))}, «¿Lo calcula ETABS?» {T(libro.Valor(Ana, 13, 7))}",
            ok && Cerca(F(13), 130) && T(libro.Valor(Ana, 13, 8)) == "ESPESOR" && T(libro.Valor(Ana, 13, 7)) == "NO", e1 ?? string.Empty);
        Check($"kg/m²: Azulejo (10 a 15) = {F(14)} kg/m² sin espesor (CARGA FIJA, sin peso volumétrico)",
            Cerca(F(14), 15) && T(libro.Valor(Ana, 14, 8)) == "CARGA FIJA" && T(libro.Valor(Ana, 14, 4)).Length == 0);
        Check($"«por cada x cm»: Relleno de concreto ligero (40 kg/m² por cada 2.54 cm) de 2.54 cm = {F(15)} kg/m²", Cerca(F(15), 40));
        Check($"y suman en CARGAS: CM total de Escaleras {cm0} → {T(libro.Valor("CARGAS", 9, 9))} y CM ETABS {etabs0} → {T(libro.Valor("CARGAS", 9, 10))} kg/m² (+185)",
            Cerca(N(libro.Valor("CARGAS", 9, 9)), cm0 + 185) && Cerca(N(libro.Valor("CARGAS", 9, 10)), etabs0 + 185));

        // Lo de siempre: un material que no está en ninguna, con su carga escrita a mano («Carga directa», E); el peso
        // volumétrico escrito a mano encima de la fórmula (en Excel), como el del ejemplo (ANALISIS!D9 = 1 500); y lo de MATERIALES.
        ok = libro.Escribir(Ana, 13, 2, "Relleno de mi obra", out _) & libro.Escribir(Ana, 13, 5, "150", out var e2);
        Check($"un material que no está en la base, con su carga directa a mano (150 kg/m²), pesa {F(13)} kg/m² como antes (tipo {T(libro.Valor(Ana, 13, 8))})",
            ok && Cerca(F(13), 150) && T(libro.Valor(Ana, 13, 8)) == "ESPESOR", e2 ?? string.Empty);
        Check($"y el peso volumétrico escrito a mano del ejemplo se queda: Aplanado de yeso con 1 500 kg/m³ (ANALISIS!D9) y 1.5 cm = {F(9)} kg/m²",
            !libro.EsFormula(Ana, 9, 4) && Cerca(N(libro.Valor(Ana, 9, 4)), 1500) && Cerca(F(9), 22.5));
        libro.Escribir(Ana, 14, 2, "Aplanado de yeso", out _);
        libro.Escribir(Ana, 14, 3, "0.02", out _);
        Check($"«Aplanado de yeso» está en MATERIALES (1 800 kg/m³) y en la NTC (1.1 a 1.5 t/m³): manda MATERIALES, {F(14)} kg/m² con 2 cm",
            Cerca(F(14), 36) && Cerca(N(libro.Valor(Ana, 14, 4)), 1800));

        // El ejemplo del libro: la CM total y la CM ETABS de los 30 usos que tiene, las que guardó Excel en el libro de
        // la empresa antes de la base (ninguno de sus materiales sale de la base: dan lo mismo).
        var distintas = Excel.Where(x => !Cerca(N(antes.Valor("CARGAS", x.Fila, 9)), x.Total) || !Cerca(N(antes.Valor("CARGAS", x.Fila, 10)), x.Etabs))
            .Select(x => $"fila {x.Fila}: {T(antes.Valor("CARGAS", x.Fila, 9))}/{T(antes.Valor("CARGAS", x.Fila, 10))} ≠ {x.Total}/{x.Etabs}").ToList();
        var cmp = antes.CompararConExcel();
        Check($"el ejemplo del libro da lo mismo que antes de la base: la CM total y la CM ETABS de sus 30 usos como las calculó Excel " +
              $"({cmp.Iguales} de {cmp.Formulas} fórmulas iguales a lo guardado)",
            distintas.Count == 0 && cmp.Diferentes.Count == 0, string.Join(" | ", distintas.Take(4).Concat(cmp.Diferentes.Take(4).Select(d => $"{d.Hoja}!{d.Celda}: {d.Excel} → {d.CadLink}"))));
        var bloques = Enumerable.Range(9, 40).Select(f => (int)N(antes.Valor("CARGAS", f, 16))).ToList();
        var primeros = string.Join(", ", bloques.Take(5));
        Check($"la columna «blq» de CARGAS dice dónde empieza el bloque de cada uso en ANALISIS ({primeros}…)",
            bloques.Select((b, i) => T(antes.Valor(Ana, b, 2)).StartsWith($"{i + 1}. ", StringComparison.Ordinal)).All(x => x),
            string.Join(", ", bloques.Select((b, i) => $"{i + 1}:{b}={T(antes.Valor(Ana, b, 2))}").Where(x => !x.Contains("=" + x.Split(':')[0] + ". ", StringComparison.Ordinal)).Take(4)));
    }

    // ------------------------------------------------------------------ 3. la lista del material

    private static void LaLista(string plantilla, string salida)
    {
        Console.WriteLine($"  [{Libro}] la lista del material en ANALISIS");
        var libro = LibroCalculo.Abrir(Copia(plantilla, salida, "cargas-lista.xlsm"));
        var lista = libro.Opciones(Ana, 6, 2) ?? Array.Empty<string>();
        var materiales = Enumerable.Range(5, 80).Select(f => T(libro.Valor("MATERIALES", f, 2))).Where(s => s.Length > 0).ToList();
        var norma = BaseDeMateriales.DeLaNorma(libro).Select(n => n.Material.Nombre).ToList();
        var alrededor = string.Join(", ", lista.Skip(materiales.Count - 1).Take(3));
        Check($"la lista del material de cada capa tiene {lista.Count}: los {materiales.Count} de MATERIALES primero y luego los de la NTC que no están en MATERIALES",
            lista.Take(materiales.Count).SequenceEqual(materiales) && lista.Skip(materiales.Count).SequenceEqual(norma.Where(n => !materiales.Contains(n))),
            $"{lista.Count}: {alrededor}");
        Check("sin vacíos ni repetidos («Aplanado de yeso», que está en las dos, una vez)", lista.All(x => x.Length > 0) && lista.Distinct().Count() == lista.Count
            && lista.Count(x => x == "Aplanado de yeso") == 1);
        Check("la misma lista en todos los bloques (el último, renglón 588)", (libro.Opciones(Ana, 588, 2) ?? Array.Empty<string>()).SequenceEqual(lista));

        // Uno tuyo en TUS MATERIALES: entra en la lista (después de MATERIALES y antes de la NTC) y pesa lo suyo.
        var tuyos = BaseDeMateriales.RenglonesTuyos(libro);
        var f1 = tuyos[0].Fila;
        var ok = libro.Escribir(Base, f1, 2, "Tabicón de mi proveedor", out _) & libro.Escribir(Base, f1, 5, "t/m³", out _)
                 & libro.Escribir(Base, f1, 6, "1.6", out _) & libro.Escribir(Base, f1, 7, "1.8", out _);
        var otra = libro.Opciones(Ana, 6, 2) ?? Array.Empty<string>();
        Check($"un material agregado en TUS MATERIALES (renglón {f1}) aparece en la lista, después de los de MATERIALES",
            ok && otra.Count == lista.Count + 1 && otra[materiales.Count] == "Tabicón de mi proveedor", string.Join(", ", otra.Skip(materiales.Count - 1).Take(3)));
        libro.Escribir(Ana, 13, 2, "Tabicón de mi proveedor", out _);
        libro.Escribir(Ana, 13, 3, "0.12", out _);
        Check($"y en ANALISIS pesa con su máximo: 0.12 × 1 800 = {T(libro.Valor(Ana, 13, 6))} kg/m²", Cerca(N(libro.Valor(Ana, 13, 6)), 216));

        // Uno tuyo con el nombre de uno de la NTC: manda el tuyo, y las dos hojas lo dicen.
        var f2 = tuyos[1].Fila;
        libro.Escribir(Base, f2, 2, "Basalto", out _);
        libro.Escribir(Base, f2, 5, "t/m³", out _);
        libro.Escribir(Base, f2, 7, "2.8", out _);
        libro.Escribir(Ana, 14, 2, "Basalto", out _);
        libro.Escribir(Ana, 14, 3, "0.1", out _);
        var filaNtc = BaseDeMateriales.DeLaNorma(libro).First(n => n.Material.Nombre == "Basalto").Fila;
        Check($"un Basalto tuyo (2.8 t/m³) manda sobre el de la NTC: 0.1 × 2 800 = {T(libro.Valor(Ana, 14, 6))} kg/m², y el aviso lo dice en los dos renglones",
            Cerca(N(libro.Valor(Ana, 14, 6)), 280) && T(libro.Valor(Base, filaNtc, 15)).Contains("TUS MATERIALES", StringComparison.Ordinal)
            && T(libro.Valor(Base, f2, 15)).Contains("NTC", StringComparison.Ordinal), $"{T(libro.Valor(Base, filaNtc, 15))} / {T(libro.Valor(Base, f2, 15))}");
        var sinUnidad = tuyos[2].Fila;
        libro.Escribir(Base, sinUnidad, 2, "Sin unidad", out _);
        libro.Escribir(Base, sinUnidad, 6, "5", out _);
        Check($"uno al que le falta la unidad lo avisa («{T(libro.Valor(Base, sinUnidad, 15))}»)",
            T(libro.Valor(Base, sinUnidad, 15)).StartsWith("Falta la unidad", StringComparison.Ordinal));
    }

    // ------------------------------------------------------------------ 4. tu archivo de materiales

    private static void TuArchivo(string plantilla, string salida)
    {
        Console.WriteLine($"  [{Libro}] tu archivo de materiales (de un proyecto a otro)");
        var carpeta = Path.Combine(salida, "LocalAppData", "CadLink");

        if (Directory.Exists(carpeta))
        {
            Directory.Delete(carpeta, recursive: true);
        }

        var ruta = Path.Combine(carpeta, ArchivoDeMateriales.NombreDeArchivo);
        Check("vive en LocalApplicationData\\CadLink\\materiales-cargas.json, junto a preferencias.json",
            ArchivoDeMateriales.RutaPorOmision() == Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CadLink", "materiales-cargas.json"));

        var a = ArchivoDeMateriales.Leer(ruta);
        Check("sin archivo, tu base está vacía (sin error)", a.Materiales.Count == 0 && a.Error is null);
        var tabicon = new MaterialDeBase("Tabicón de mi proveedor", "t/m³", 1.6, 1.8, Grupo: "Mampostería", Nota: "Catálogo 2026");
        var corcho = new MaterialDeBase("Aislante de corcho", "kg/m²", 3, 4, 2.54);
        a.Poner(tabicon);
        a.Poner(corcho);
        Check("se guarda (creando la carpeta)", a.Guardar() && File.Exists(ruta), a.Error ?? string.Empty);
        using (var doc = JsonDocument.Parse(File.ReadAllText(ruta)))
        {
            var texto = File.ReadAllText(ruta);
            Check("es un JSON que se lee a mano: versión 1, los dos materiales con sus acentos", doc.RootElement.GetProperty("version").GetInt32() == 1
                && doc.RootElement.GetProperty("materiales").GetArrayLength() == 2 && texto.Contains("Tabicón", StringComparison.Ordinal) && texto.Contains("t/m³", StringComparison.Ordinal));
        }

        var b = ArchivoDeMateriales.Leer(ruta);
        Check("y se vuelve a leer igual", b.Materiales.SequenceEqual(new[] { tabicon, corcho }), string.Join(" | ", b.Materiales));

        // Un libro nuevo: le pone los dos en TUS MATERIALES.
        var copia = Copia(plantilla, salida, "cargas-tus-materiales.xlsm");
        var libro = LibroCalculo.Abrir(copia);
        var u = BaseDeMateriales.Unir(libro, b);
        Check($"al abrir un libro de cargas se le ponen tus materiales: {string.Join(", ", u.AlLibro)} («{u.Texto()}»)",
            u.AlLibro.SequenceEqual(new[] { tabicon.Nombre, corcho.Nombre }) && BaseDeMateriales.Tuyos(libro).SequenceEqual(new[] { tabicon, corcho }) && libro.HayCambios);
        Check("y salen en la lista de ANALISIS", (libro.Opciones(Ana, 6, 2) ?? Array.Empty<string>()).Contains("Aislante de corcho"));
        libro.Escribir(Ana, 13, 2, "Aislante de corcho", out _);
        libro.Escribir(Ana, 13, 3, "0.0508", out _);
        Check($"y en ANALISIS pesan: aislante de corcho (4 kg/m² por cada 2.54 cm) de 5.08 cm = {T(libro.Valor(Ana, 13, 6))} kg/m²", Cerca(N(libro.Valor(Ana, 13, 6)), 8));
        libro.Guardar(copia);
        var reabierto = LibroCalculo.Abrir(copia);
        Check("guardado, el libro los conserva (y sus macros: el mismo xl/vbaProject.bin)", BaseDeMateriales.Tuyos(reabierto).SequenceEqual(new[] { tabicon, corcho })
            && Huella(copia) == Huella(plantilla));
        var otraVez = BaseDeMateriales.Unir(reabierto, ArchivoDeMateriales.Leer(ruta));
        Check("volver a abrirlo no cambia nada", !otraVez.CambioElLibro && otraVez.AlArchivo.Count == 0 && otraVez.Texto().Length == 0, otraVez.Texto());

        // Un libro que ya tiene uno con otros valores (un proyecto viejo): se queda con el suyo, y se dice.
        var viejo = LibroCalculo.Abrir(Copia(plantilla, salida, "cargas-viejo.xlsm"));
        var fv = BaseDeMateriales.RenglonesTuyos(viejo)[0].Fila;
        BaseDeMateriales.Escribir(viejo, fv, tabicon with { Maximo = 2.0 });
        BaseDeMateriales.Escribir(viejo, fv + 1, new MaterialDeBase("Teja de mi región", "kg/m²", 70, 75));
        var archivo = ArchivoDeMateriales.Leer(ruta);
        var uv = BaseDeMateriales.Unir(viejo, archivo);
        Check($"un libro con el mismo material y otros valores se queda con los suyos y CadLink lo dice («{uv.Texto()}»)",
            uv.Distintos.SequenceEqual(new[] { tabicon.Nombre }) && BaseDeMateriales.Leer(viejo, fv)!.Maximo == 2.0 && ArchivoDeMateriales.Leer(ruta).Buscar(tabicon.Nombre)!.Maximo == 1.8);
        Check("y lo que ese libro tiene y tu base no (lo agregaste en Excel, o es de un proyecto viejo) pasa a tu base",
            uv.AlArchivo.SequenceEqual(new[] { "Teja de mi región" }) && ArchivoDeMateriales.Leer(ruta).Tiene("Teja de mi región") && uv.AlLibro.SequenceEqual(new[] { corcho.Nombre }));

        // Lo que se escribe en CadLink: se guarda al momento; cambiarle el nombre o borrarlo lo quita de tu base.
        var f = BaseDeMateriales.RenglonesTuyos(libro).First(r => r.Material is null).Fila;
        var antes = BaseDeMateriales.Leer(libro, f);
        libro.Escribir(Base, f, 2, "Losa de vidrio", out _);
        libro.Escribir(Base, f, 5, "t/m³", out _);
        archivo = ArchivoDeMateriales.Leer(ruta);
        var sinValor = BaseDeMateriales.AlEscribir(libro, f, antes, archivo);
        antes = BaseDeMateriales.Leer(libro, f);
        libro.Escribir(Base, f, 7, "2.5", out _);
        var dicho = BaseDeMateriales.AlEscribir(libro, f, antes, archivo);
        Check($"lo que escribes en TUS MATERIALES desde CadLink se guarda cuando está completo («{dicho}»)",
            sinValor is null && dicho is not null && ArchivoDeMateriales.Leer(ruta).Buscar("Losa de vidrio")?.Maximo == 2.5, sinValor ?? string.Empty);
        antes = BaseDeMateriales.Leer(libro, f);
        libro.Escribir(Base, f, 2, "Losa de vidrio templado", out _);
        dicho = BaseDeMateriales.AlEscribir(libro, f, antes, archivo);
        var leido = ArchivoDeMateriales.Leer(ruta);
        Check("cambiarle el nombre: el nuevo entra y el de antes sale (y queda como borrado)",
            leido.Tiene("Losa de vidrio templado") && !leido.Tiene("Losa de vidrio") && leido.Borrado("Losa de vidrio"), dicho ?? string.Empty);
        antes = BaseDeMateriales.Leer(libro, BaseDeMateriales.RenglonesTuyos(libro)[0].Fila);
        libro.Escribir(Base, BaseDeMateriales.RenglonesTuyos(libro)[0].Fila, 2, string.Empty, out _);
        dicho = BaseDeMateriales.AlEscribir(libro, BaseDeMateriales.RenglonesTuyos(libro)[0].Fila, antes, archivo);
        leido = ArchivoDeMateriales.Leer(ruta);
        Check($"borrar uno desde CadLink lo quita de tu base («{dicho}»)", !leido.Tiene(tabicon.Nombre) && leido.Borrado(tabicon.Nombre));
        var conElBorrado = LibroCalculo.Abrir(copia);
        var ub = BaseDeMateriales.Unir(conElBorrado, leido);
        Check("y un libro que todavía lo tiene se queda con el suyo, sin volverlo a meter en tu base",
            BaseDeMateriales.Tuyos(conElBorrado).Any(m => m.Nombre == tabicon.Nombre) && !ub.AlArchivo.Contains(tabicon.Nombre) && !ArchivoDeMateriales.Leer(ruta).Tiene(tabicon.Nombre));
        Check("en un renglón de la NTC no se guarda nada (es del libro)", BaseDeMateriales.AlEscribir(libro, BaseDeMateriales.DeLaNorma(libro)[0].Fila, null, archivo) is null);

        // Lo que no cabe, y un archivo dañado.
        File.Delete(Path.Combine(salida, "muchos.json"));
        var muchos = ArchivoDeMateriales.Leer(Path.Combine(salida, "muchos.json"));
        var lugares = BaseDeMateriales.RenglonesTuyos(LibroCalculo.Abrir(plantilla)).Count;

        for (var i = 1; i <= lugares + 2; i++)
        {
            muchos.Poner(new MaterialDeBase($"Material {i}", "kg/m²", i, i));
        }

        var lleno = LibroCalculo.Abrir(Copia(plantilla, salida, "cargas-lleno.xlsm"));
        var ul = BaseDeMateriales.Unir(lleno, muchos);
        Check($"si no caben todos ({lugares} renglones), se ponen los que caben y se dice cuáles no («{ul.Texto()}»)",
            ul.AlLibro.Count == lugares && ul.SinLugar.Count == 2);
        File.WriteAllText(ruta, "{ esto no es JSON");
        var danado = ArchivoDeMateriales.Leer(ruta);
        Check($"un archivo dañado no se pierde: se aparta como «.dañado», se empieza vacío y se dice («{danado.Error}»)",
            danado.Materiales.Count == 0 && danado.Error is not null && File.Exists(ruta + ".dañado") && !File.Exists(ruta));
    }

    private static string Huella(string libro)
    {
        using var z = System.IO.Compression.ZipFile.OpenRead(libro);
        using var s = z.GetEntry("xl/vbaProject.bin")!.Open();
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(s));
    }

    // ------------------------------------------------------------------ 5. en la memoria

    private static void EnLaMemoria(string hojas, string salida)
    {
        Console.WriteLine($"  [{Libro}] el libro sigue saliendo en la memoria");
        var carpeta = Path.Combine(salida, "Memoria con cargas");

        if (Directory.Exists(carpeta))
        {
            Directory.Delete(carpeta, recursive: true);
        }

        Directory.CreateDirectory(carpeta);
        var p = EditorMemoria.Nueva(new DatosMemoria { Proyecto = "CASA DE PRUEBA" });
        // Ronda 27: el libro de antes (el de 1.3 es ahora el de las NTC 2023, con su prueba [42]).
        var entrada = CatalogoMemoria.CargasAnterior;
        var rel = ExportadorExcel.CopiarPlantilla(Path.Combine(hojas, entrada.Archivo), carpeta);
        var libro = LibroConFormato.Abrir(ArchivoMemoria.Absoluta(carpeta, rel));
        var propuestas = CatalogoMemoria.HojasPropuestas(entrada, libro.Hojas.Select(h => (h.Nombre, h.Oculta)).ToList());
        Check($"propone las hojas de antes para la memoria, sin la base ({string.Join(", ", propuestas)})",
            propuestas.SequenceEqual(new[] { "CARGAS", "ANALISIS", "MATERIALES", "CARGAS VIVAS" }));
        EditorMemoria.AgregarHoja(p, entrada, rel, propuestas);
        var doc = new ArmadorMemoria(carpeta).Armar(p);
        var suyas = doc.Cuerpo.OfType<BloqueTabla>().Where(t => t.Libro.Contains("ANALISIS DE CARGAS", StringComparison.Ordinal)).ToList();
        var textos = suyas.SelectMany(t => t.Tabla.Filas).SelectMany(f => f.Celdas).Where(c => c is not null).Select(c => c!.Texto).ToList();
        var errores = textos.Where(t => t is "#¡VALOR!" or "#¡DIV/0!" or "#¿NOMBRE?" or "#¡REF!" or "#N/A" or "#VALUE!" or "#NAME?" or "#REF!").Distinct().ToList();
        var conError = string.Join(", ", errores);
        Check($"sale en la memoria: {suyas.Count} tablas, con «Escaleras» y su carga muerta, sin errores de Excel",
            suyas.Count >= 4 && textos.Contains("Escaleras") && textos.Any(t => t.Contains("341.5", StringComparison.Ordinal) || t.Contains("341.50", StringComparison.Ordinal)) && errores.Count == 0,
            $"{suyas.Count} tablas · {conError}");
        Check("y la memoria no pide abrir el libro en Excel (sus resultados van guardados)", !doc.Avisos.Any(a => a.Contains("ANALISIS DE CARGAS", StringComparison.Ordinal)),
            string.Join(" | ", doc.Avisos));
    }
}
