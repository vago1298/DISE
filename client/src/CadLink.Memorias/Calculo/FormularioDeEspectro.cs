using System.Text.RegularExpressions;
using CadLink.Memorias.Excel;

namespace CadLink.Memorias.Calculo;

// ============================================================================
//  LOS DATOS DE LAS HOJAS DE ESPECTRO DEL MDOC, CADA UNO EN SU RENGLON Y EN SU APARTADO
//
//  «Esa parte de los espectros dale un mejor formato» (el usuario, ronda 10). En ESPECTRO (ER) MOC 2015 y
//  ESPECTRO (EPR) MOC 2015 los datos estan en tres columnas de formulario, uno junto a otro en el mismo
//  renglon de la hoja («Tipo de suelo: [I]  QY: 2  [500] [20] 0.16»), y la a0r de PRODISIS y las crujias
//  estan fuera del area de impresion (U8:V10). Leidos renglon por renglon, como las demas hojas, salian
//  pegados al dato de la izquierda y sin nombre claro. Aqui cada dato sale en su propio renglon, con su
//  nombre (el rotulo de la hoja, completo, y lo que es), su unidad y una nota de donde sale, en apartados
//  en el orden en que se usan: el sitio y el suelo, el tipo de estructura y su comportamiento, el factor
//  por redundancia (con las crujias, que lo mueven), los parametros del espectro y los coeficientes para el
//  analisis estatico.
//
//  POR QUE NO ES UNA REGLA GENERAL: partir un renglon de formulario en sus pares «rotulo: valor» si se
//  puede en general, pero los apartados (que dato va con cual y en que orden) son de ingenieria y no salen
//  de la forma de la hoja; y una regla que reordenara por columnas cambiaria otras hojas que hoy se leen
//  bien (la vista de las 119 hojas se comparo antes y despues: solo cambian estas dos y lo que dice el
//  reporte sismo10.md). Por eso es una lista explicita, como la de ImagenesDeLaApp: cada dato se busca por
//  su rotulo en la hoja (no por su celda), asi una columna movida no lo rompe, y lo que no se encuentra no
//  sale (en EPR no hay crujias: su ρ sale de ER).
//
//  Ronda 18: el apartado de los coeficientes para el analisis estatico va primero, justo arriba de la grafica del espectro
//  (que sale del recuadro y va con el: GraficaDelSismoApp); el titulo de la hoja que encabezaba el recuadro («VALORES QUE
//  MODIFICAN EL ESPECTRO») no sale, y lo que queda de la hoja sin ser nada (renglones de cajas vacias) tampoco.
//
//  Solo cambia la vista como app: la hoja, sus formulas, Excel y la memoria quedan igual. Se aplica en las
//  hojas que SismoDeHoja reconoce como de espectro del MDOC (por su contenido, no por su nombre).
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Donde esta el valor de un rotulo: a su derecha (despues de su celda combinada), abajo, o dos renglones abajo.</summary>
internal enum LugarDelValor
{
    Derecha,
    Abajo,
    DosAbajo,
}

/// <summary>
/// Un dato del formulario: el rotulo que se busca en la hoja (sin acentos, minusculas, sin «:»), donde esta su
/// valor, lo que es (va antes del rotulo: «Factor de comportamiento sísmico en X, QX», como «Claro corto, a1»),
/// su unidad, su nota, si se toma el rotulo cuyo valor es una formula (true), uno escrito (false) o el primero
/// (null), si se escribe aunque ninguna formula lo use (EsDato: la Tr de PRODISIS, que la hoja solo anota) y si el
/// nombre es solo «Que» (SinRotulo: el tipo de terreno por Vs y Hs no tiene rotulo propio, se busca por el de Vs).
/// </summary>
internal sealed record DatoDeEspectro(string Rotulo, LugarDelValor Lugar, string? Que, string? Unidad, string? Nota,
    bool? ConFormula = null, bool EsDato = false, bool SinRotulo = false);

internal sealed record ApartadoDeEspectro(string Titulo, IReadOnlyList<DatoDeEspectro> Datos);

internal static class FormularioDeEspectro
{
    /// <summary>Hasta que columna se buscan los rotulos y sus valores (AK: el ρ maximo de la hoja).</summary>
    public const int UltimaColumna = 40;

    /// <summary>Los apartados, en el orden en que se usan los datos. Lo que dicen las notas sale de las formulas de la hoja.</summary>
    public static readonly IReadOnlyList<ApartadoDeEspectro> Apartados = new[]
    {
        new ApartadoDeEspectro(ImagenesDeLaApp.ApartadoDelSitio, new[]
        {
            new DatoDeEspectro("zona sismica", LugarDelValor.Derecha, null, null, "A, B, C o D (MDOC CFE 2015, figura 1.2 y tabla 1.3)."),
            new DatoDeEspectro("a0r", LugarDelValor.Derecha, "Aceleración máxima en roca de PRODISIS", "cm/s²",
                "La del sitio, de PRODISIS (en ER, la del nivel de referencia; en EPR, la del periodo de retorno). Se escribe aquí.", ConFormula: false),
            new DatoDeEspectro("tr", LugarDelValor.Derecha, "Periodo de retorno de PRODISIS", "años",
                "El que da PRODISIS junto con esa a0r. La hoja solo lo anota: no entra en sus cuentas.", EsDato: true),
            new DatoDeEspectro("a0r", LugarDelValor.Derecha, "Aceleración máxima en roca que usa la hoja", "cm/s²",
                "La de PRODISIS; en ER, con los límites de la tabla 1.11 (de 32 a 490 cm/s²).", ConFormula: true),
            new DatoDeEspectro("datos del suelo", LugarDelValor.Derecha, null, null,
                "Con «Si», Vs y Hs dicen el periodo y el tipo de terreno que le tocan al sitio. Es de referencia: la hoja usa el tipo de terreno y el Ts que se escriben abajo."),
            new DatoDeEspectro("vs", LugarDelValor.Abajo, "Velocidad de ondas de cortante del depósito", "m/s", null),
            new DatoDeEspectro("hs", LugarDelValor.Abajo, "Espesor del depósito", "m", null),
            new DatoDeEspectro("ts", LugarDelValor.Abajo, "Periodo del depósito (4·Hs/Vs)", "s", null),
            new DatoDeEspectro("vs", LugarDelValor.DosAbajo, "Tipo de terreno por Vs y Hs", null, "De referencia, para escoger el tipo de terreno.", SinRotulo: true),
            new DatoDeEspectro("tipo de suelo", LugarDelValor.Derecha, null, null,
                "I, II o III: con él salen Fsit, Fres, Ta, Tb, Tc, k y r (tablas del MDOC)."),
            new DatoDeEspectro("ts", LugarDelValor.Derecha, "Periodo dominante del terreno", "s",
                "El que usa el espectro (β, Acd y la rama de periodos largos)."),
        }),
        new ApartadoDeEspectro("Tipo de estructura y comportamiento", new[]
        {
            new DatoDeEspectro("tipo de estructura", LugarDelValor.Derecha, null, null, "A+, A1, A2, B1 o B2: da el factor de importancia FIE."),
            new DatoDeEspectro("fie", LugarDelValor.Derecha, "Factor de importancia estructural", null, "Tabla 1.4: A+ 1.75; A1 y A2 1.5; B1 y B2 1.0."),
            new DatoDeEspectro("amortiguamiento", LugarDelValor.Derecha, null, null,
                "ζe: 5 % salvo que TIPOS DE ESTRUCTURA diga otro (con «Aplicar» = SI); corrige el espectro con β."),
            new DatoDeEspectro("qx", LugarDelValor.Derecha, "Factor de comportamiento sísmico en X", null,
                "De TIPOS DE ESTRUCTURA si ahí «Aplicar» = SI; si no, 2."),
            new DatoDeEspectro("qy", LugarDelValor.Derecha, "Factor de comportamiento sísmico en Y", null,
                "De TIPOS DE ESTRUCTURA si ahí «Aplicar» = SI; si no, 2."),
            new DatoDeEspectro("ro", LugarDelValor.Derecha, "Sobrerresistencia índice", null,
                "De TIPOS DE ESTRUCTURA si ahí «Aplicar» = SI; si no, 2. Con Ro sale R en la tabla del espectro."),
            new DatoDeEspectro("a", LugarDelValor.Derecha, "Factor correctivo por irregularidad (α)", null,
                "De IRREGULARIDADES (3.3.2.4, tabla 3.2): 1 regular; 0.9 o 0.8 irregular; 0.7 fuertemente irregular."),
        }),
        new ApartadoDeEspectro("Factor por redundancia ρ (3.3.1.4)", new[]
        {
            new DatoDeEspectro("crujias x", LugarDelValor.Derecha, null, null,
                "Crujías de cada marco o línea de defensa en X: 1 da ρx = 0.8; 2, 1.0; 3 o más, 1.25."),
            new DatoDeEspectro("crujias y", LugarDelValor.Derecha, null, null,
                "Crujías de cada marco o línea de defensa en Y: 1 da ρy = 0.8; 2, 1.0; 3 o más, 1.25."),
            new DatoDeEspectro("ρ max (3.3.1.4)", LugarDelValor.Abajo, null, null,
                "1.25; 1 si no se cumple la condición 10 u 11 de IRREGULARIDADES o si es fuertemente irregular (no se reducen las ordenadas)."),
            new DatoDeEspectro("ρx", LugarDelValor.Derecha, "Factor por redundancia en X", null, "El de las crujías en X, sin pasar del máximo."),
            new DatoDeEspectro("ρy", LugarDelValor.Derecha, "Factor por redundancia en Y", null, "El de las crujías en Y, sin pasar del máximo."),
        }),
        new ApartadoDeEspectro("Parámetros del espectro", new[]
        {
            new DatoDeEspectro("a0", LugarDelValor.Derecha, "Aceleración máxima del terreno", "cm/s²",
                "Fsit · a0r con los límites de la tabla 1.11 (según el terreno), por FIE."),
            new DatoDeEspectro("c", LugarDelValor.Derecha, "Ordenada de la meseta del espectro", "cm/s²",
                "Fres · Fsit · a0r con los límites de la tabla 1.11, por FIE."),
            new DatoDeEspectro("acd", LugarDelValor.Derecha, "¿Se aplica el factor Acd?", null,
                "Con «Si», Sa se multiplica por Acd(Te) = máx(1, 0.8 + 1/(2 + 5·|2·Te/Ts − 1|⁵)), la columna Acd de la tabla."),
        }),
        new ApartadoDeEspectro(ApartadoDeCoeficientes, new[]
        {
            new DatoDeEspectro("coeficiente para analisis estatico (x)", LugarDelValor.Derecha, null, null, "El mayor ax (g) de la tabla del espectro."),
            new DatoDeEspectro("coeficiente para analisis estatico (y)", LugarDelValor.Derecha, null, null, "El mayor ay (g) de la tabla del espectro."),
        }),
    };

    /// <summary>
    /// Pone los apartados del formulario despues del apartado del recuadro sismico y quita de los demas los
    /// renglones donde estaban esos datos. «textos»: lo que hay arriba de la tabla del espectro, hasta la columna
    /// UltimaColumna (valores de la hoja, tambien fuera del area de impresion); «celda»: lo que es una celda para
    /// la app (como en AppDeHoja.Armar: CampoApp, texto o null); «visible»: si la celda se ve.
    /// </summary>
    public static void Poner(List<BloqueApp> bloques, LibroCalculo calc, HojaConFormato hf, SismoApp sismo,
        IReadOnlyDictionary<(int Fila, int Columna), object?> valores, Func<int, int, object?> celda, Func<int, int, bool> visible,
        Dictionary<(int Fila, int Columna), RangoCeldas> combinadas)
    {
        var hasta = Math.Max(1, sismo.Curva.PrimeraFila - 2);
        var rotulos = valores
            .Where(kv => kv.Key.Fila <= hasta && kv.Key.Columna <= UltimaColumna && kv.Value is string s && s.Trim().Length > 0 && visible(kv.Key.Fila, kv.Key.Columna))
            .OrderBy(kv => kv.Key.Fila).ThenBy(kv => kv.Key.Columna)
            .Select(kv => (Celda: kv.Key, Texto: ((string)kv.Value!).Trim()))
            .ToList();
        var usadas = new HashSet<(int Fila, int Columna)>();
        var nuevos = new List<BloqueApp>();

        foreach (var ap in Apartados)
        {
            var bloque = new BloqueApp { Titulo = ap.Titulo, Fila = sismo.Fila };

            foreach (var d in ap.Datos)
            {
                if (Buscar(d, rotulos, valores, calc, hf.Nombre, celda, combinadas, usadas) is not { } r)
                {
                    continue;
                }

                usadas.Add((r.Valores[0].Fila, r.Valores[0].Columna));
                bloque.Partes.Add(r);
            }

            if (bloque.Partes.Count > 0)
            {
                nuevos.Add(bloque);
            }
        }

        if (nuevos.Count == 0)
        {
            return;
        }

        // Los renglones de donde salieron los datos: sin ellos (lo que llevaran y no este en el formulario se queda).
        foreach (var b in bloques)
        {
            for (var i = b.Partes.Count - 1; i >= 0; i--)
            {
                if (b.Partes[i] is RenglonApp r && r.Valores.Any(v => usadas.Contains((v.Fila, v.Columna))))
                {
                    var resto = r.Valores.Where(v => !usadas.Contains((v.Fila, v.Columna))).ToList();

                    if (resto.Count == 0)
                    {
                        b.Partes.RemoveAt(i);
                    }
                    else
                    {
                        b.Partes[i] = r with { Valores = resto, Entre = null };
                    }
                }
            }
        }

        QuitarSobrantes(bloques);

        // «Pon los coeficientes para el analisis estatico arriba, de hecho ponlos justo arriba de la grafica del espectro» (ronda 18):
        // su apartado va justo despues del recuadro del analisis sismico y la grafica del espectro (la del recuadro) sale de el y va
        // abajo de los coeficientes (GraficaDelSismoApp), antes del sitio y el suelo.
        if (nuevos.FirstOrDefault(b => b.Titulo == ApartadoDeCoeficientes) is { } coeficientes)
        {
            nuevos.Remove(coeficientes);
            nuevos.Insert(0, coeficientes);
            coeficientes.Partes.Add(new GraficaDelSismoApp(sismo));
            sismo.GraficaAparte = true;
        }

        var k = bloques.FindIndex(b => b.Partes.Contains(sismo));

        // El titulo del apartado del recuadro («VALORES QUE MODIFICAN EL ESPECTRO», M3 de la hoja) no sale (ronda 18: «todos esos
        // titulos quitalos de las vistas porque en la parte izquierda ya hay un menu»): el recuadro va solo, sin encabezado.
        if (k >= 0 && bloques[k].Titulo is not null)
        {
            var sinTitulo = new BloqueApp { Fila = bloques[k].Fila, Panel = bloques[k].Panel };
            sinTitulo.Partes.AddRange(bloques[k].Partes);
            sinTitulo.Botones.AddRange(bloques[k].Botones);
            bloques[k] = sinTitulo;
        }

        bloques.InsertRange(k < 0 ? Math.Min(1, bloques.Count) : k + 1, nuevos);
    }

    /// <summary>El titulo del apartado de los coeficientes para el analisis estatico (va justo arriba de la grafica del espectro).</summary>
    public const string ApartadoDeCoeficientes = "Coeficientes para el análisis estático";

    /// <summary>
    /// Lo que queda de la hoja y no es nada (ronda 18): un renglon cuyos valores son todos cajas vacias de datos (el «Tipo de suelo» con
    /// dos cajas vacias que quedaba abajo de la grafica cuando su lista no tenia valor) y, en las tablas, los renglones que solo tienen
    /// cajas vacias (B17, bajo Ta en «Parámetros sísmicos del MOC 2015»: una celda vacia que solo nombra la formula de A20, que pone «Ta»
    /// en una columna que no se ve). En Excel siguen igual.
    /// </summary>
    private static void QuitarSobrantes(List<BloqueApp> bloques)
    {
        static bool Vacio(object? x) => x is null || x is CampoApp { EsDato: true } c && c.Texto.Trim().Length == 0 && c.Crudo.Trim().Length == 0
                                        || x is string t && t.Trim().Length == 0;

        foreach (var b in bloques)
        {
            for (var i = b.Partes.Count - 1; i >= 0; i--)
            {
                if (b.Partes[i] is RenglonApp r && r.Valores.Count > 0 && r.Valores.All(v => Vacio(v)))
                {
                    b.Partes.RemoveAt(i);
                }
                else if (b.Partes[i] is TablaApp t && t.Filas.Any(f => f.All(Vacio)) && t.Filas.Any(f => !f.All(Vacio)))
                {
                    b.Partes[i] = t with { Filas = t.Filas.Where(f => !f.All(Vacio)).ToList() };
                }
            }
        }
    }

    /// <summary>El renglon de un dato del formulario, o null si su rotulo no esta en la hoja (o ya se uso su valor).</summary>
    private static RenglonApp? Buscar(DatoDeEspectro d, List<((int Fila, int Columna) Celda, string Texto)> rotulos,
        IReadOnlyDictionary<(int Fila, int Columna), object?> valores, LibroCalculo calc, string hoja, Func<int, int, object?> celda,
        Dictionary<(int Fila, int Columna), RangoCeldas> combinadas, HashSet<(int Fila, int Columna)> usadas)
    {
        foreach (var (rc, texto) in rotulos)
        {
            // Los de una letra («a:», «C:») llevan sus dos puntos: una «A» o una «B» suelta de la hoja no es rotulo.
            if (SismoDeHoja.Normal(texto) != d.Rotulo || (d.Rotulo.Length <= 2 && !texto.EndsWith(':')))
            {
                continue;
            }

            (int Fila, int Columna)? lugar = null;

            if (d.Lugar == LugarDelValor.Derecha)
            {
                var desde = (combinadas.TryGetValue(rc, out var r) ? r.Columna2 : rc.Columna) + 1;

                for (var c = desde; c <= Math.Min(UltimaColumna, desde + 3); c++)
                {
                    if (valores.TryGetValue((rc.Fila, c), out var v) && v is not null && !(v is string s && s.Trim().Length == 0))
                    {
                        lugar = (rc.Fila, c);
                        break;
                    }
                }

                // Un dato que todavia no tiene valor (el tipo de suelo de una lista vacia): su caja, junto al rotulo. Antes no se
                // encontraba y su renglon quedaba suelto abajo de la grafica, con el rotulo y sus cajas vacias.
                if (lugar is null && celda(rc.Fila, desde) is CampoApp { EsDato: true } vacio && !usadas.Contains((vacio.Fila, vacio.Columna)))
                {
                    lugar = (rc.Fila, desde);
                }
            }
            else
            {
                lugar = (rc.Fila + (d.Lugar == LugarDelValor.Abajo ? 1 : 2), rc.Columna);
            }

            if (lugar is not { } l || usadas.Contains(l))
            {
                continue;
            }

            valores.TryGetValue(l, out var valor);

            if (valor is null && celda(l.Fila, l.Columna) is not CampoApp { EsDato: true })
            {
                continue;
            }

            var formula = calc.EsFormula(hoja, l.Fila, l.Columna) && calc.FormulaEscrita(hoja, l.Fila, l.Columna) is null;

            if (d.ConFormula is { } cf && cf != formula)
            {
                continue;
            }

            var campo = celda(l.Fila, l.Columna) switch
            {
                CampoApp c => c,
                string t when d.EsDato => new CampoApp(l.Fila, l.Columna, true, t, valor switch
                {
                    double x => ConvExcel.NumeroATexto(x),
                    null => string.Empty,
                    _ => ConvExcel.Texto(valor),
                }, string.Empty, calc.Opciones(hoja, l.Fila, l.Columna)),
                _ => null,
            };

            // Un rotulo con un texto a su lado (no un dato ni un resultado) no es el de este dato.
            if (campo is null)
            {
                continue;
            }

            var rotulo = Regex.Replace(texto, @"\s*:\s*$", string.Empty).Trim();
            var nombre = d.Que is null ? rotulo : d.SinRotulo ? d.Que : d.Que + ", " + rotulo;
            // La unidad, salvo que el resultado ya la traiga en su formato («217.43 cm/s²»); la caja de un dato muestra
            // el numero sin su formato, asi que el dato la lleva siempre a un lado.
            var unidad = d.Unidad is { } u && (campo.EsDato || !campo.Texto.TrimEnd().EndsWith(u, StringComparison.Ordinal)) ? u : null;

            // Un dato que en esta hoja es una referencia a otra (en EPR casi todo sale de ER): se dice donde se cambia.
            var nota = d.Nota;

            if (!campo.EsDato && SismoDeHoja.HojaReferida(calc, hoja, l.Fila, l.Columna) is { } otra)
            {
                nota = "Sale de «" + otra.Trim() + "» (se cambia ahí)." + (nota is null ? string.Empty : " " + nota);
            }

            return new RenglonApp(l.Fila, nombre, new[] { campo }, unidad, nota);
        }

        return null;
    }
}
