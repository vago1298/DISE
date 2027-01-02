using System.Globalization;
using System.Text;
using CadLink.Diseno.Integracion;

namespace CadLink.Diseno.Graficos;

// ============================================================================
//  LAS DEMANDAS DEL DIAGRAMA: DE UN TEXTO PEGADO O DEL MODELO DE ETABS
//
//  DE UN TEXTO. Renglones «Nombre  P  Mx  My» en t y t·m, con P positiva en compresión, pegados de
//  Excel o escritos a mano. Las columnas van separadas por tabuladores (lo que copia Excel), por
//  punto y coma o por espacios; con espacios el nombre puede llevar espacios: los tres últimos
//  campos son los números y lo de antes es el nombre. El decimal puede ser punto o coma: si un número
//  trae los dos («1,234.5» o «1.234,5»), el último es el decimal y el otro separa los miles; si trae
//  uno solo una vez, es el decimal; repetido, separa los miles. Se acepta el signo menos tipográfico.
//  Los renglones vacíos se saltan, y también los encabezados: los renglones sin ningún número antes
//  del primer renglón con datos. Lo que no se entiende va a los errores con su número de renglón;
//  nunca se adivina un valor.
//
//  DEL MODELO. La conversión de las resultantes de ETABS a la convención del motor es la de
//  EnsambleDeColumnas (x del motor sobre el eje local 2):
//      Pu = −P,   Mx = −M2,   My = M3.
//    - Columnas: EnsambleDeColumnas.Combinaciones da una combinación por combinación de un solo
//      valor y las ocho esquinas G ± S en las de varios valores (Max y Min); de cada una salen dos
//      demandas, la del extremo de abajo y la del de arriba.
//    - Piers (muros de concreto armado): el eje 2 del pier va a lo largo del muro, que es la x de
//      la sección del muro: My = M3 es el momento en el plano y Mx = −M2 el de fuera del plano.
//      De cada combinación, la fuerza de abajo («Bottom») y la de arriba («Top»), cada una con su
//      propia P. PierForce no dice cuál renglón es Max y cuál Min: dos o más renglones en el mismo
//      lugar son una combinación de varios valores, y se arman las ocho esquinas G ± S como en las
//      columnas, con G = (máx + mín)/2 y S = (máx − mín)/2 de cada componente.
//  Una combinación que el elemento no trae se avisa y no se rellena con nada.
//
//  Escrito desde cero para CadLink.
// ============================================================================

/// <summary>Las demandas del diagrama: de un texto pegado o del modelo de ETABS.</summary>
public static class DemandasDelDiagrama
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>
    /// Renglones pegados de Excel o escritos: «Nombre  P  Mx  My», en t y t·m, P positiva en
    /// compresión; separados por tabulador, punto y coma o espacios; coma o punto decimal. Se saltan
    /// los encabezados y los renglones vacíos; los que no se entienden van a <paramref name="errores"/>
    /// con su número de renglón (desde 1).
    /// </summary>
    public static List<DemandaDeInteraccion> DeTexto(string texto, List<string> errores)
    {
        ArgumentNullException.ThrowIfNull(errores);
        var salida = new List<DemandaDeInteraccion>();
        var renglones = (texto ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');

        for (var i = 0; i < renglones.Length; i++)
        {
            var numero = i + 1;
            var renglon = renglones[i].Trim();

            if (renglon.Length == 0)
            {
                continue;
            }

            var campos = Campos(renglon, out var porEspacios);

            if (!campos.Any(c => Numero(c, out _)))
            {
                // Un encabezado («Combinación  P (t)  Mx (t·m)  My (t·m)») va antes de los datos.
                if (salida.Count == 0)
                {
                    continue;
                }

                errores.Add($"Renglón {numero}: «{Recortar(renglon)}» no trae números; se esperaba «Nombre  P  Mx  My» en t y t·m.");
                continue;
            }

            if (campos.Count < 3 || (!porEspacios && campos.Count > 4))
            {
                errores.Add($"Renglón {numero}: «{Recortar(renglon)}» trae {campos.Count} columnas; se esperaba «Nombre  P  Mx  My» en t y t·m.");
                continue;
            }

            var n = campos.Count;

            if (!Numero(campos[n - 3], out var p) || !Numero(campos[n - 2], out var mx) || !Numero(campos[n - 1], out var my))
            {
                errores.Add($"Renglón {numero}: «{Recortar(renglon)}» no se entiende; se esperaba «Nombre  P  Mx  My» en t y t·m.");
                continue;
            }

            var nombre = string.Join(" ", campos.Take(n - 3)).Trim();
            salida.Add(new DemandaDeInteraccion(nombre.Length > 0 ? nombre : $"Renglón {numero}",
                UnidadesMks.TonAKg(p), UnidadesMks.TonMetroAKgCm(mx), UnidadesMks.TonMetroAKgCm(my)));
        }

        return salida;
    }

    /// <summary>
    /// El texto de vuelta, para llenar la caja: un renglón por demanda, «Nombre ⇥ P ⇥ Mx ⇥ My» en t y
    /// t·m con punto decimal, separados con tabuladores y renglones de Windows (\r\n). DeTexto lo lee igual.
    /// </summary>
    public static string ATexto(IEnumerable<DemandaDeInteraccion> demandas)
    {
        ArgumentNullException.ThrowIfNull(demandas);
        var sb = new StringBuilder();

        foreach (var d in demandas)
        {
            var nombre = (d.Nombre ?? string.Empty).Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
            sb.Append(nombre).Append('\t')
              .Append(UnidadesMks.KgATon(d.Pu).ToString("0.###", Inv)).Append('\t')
              .Append(UnidadesMks.KgCmATonMetro(d.Mux).ToString("0.####", Inv)).Append('\t')
              .Append(UnidadesMks.KgCmATonMetro(d.Muy).ToString("0.####", Inv)).Append("\r\n");
        }

        return sb.ToString();
    }

    /// <summary>
    /// Las de una columna del modelo de ETABS con las combinaciones elegidas: dos por combinación (o
    /// por esquina G ± S en las de varios valores), la de abajo y la de arriba, con
    /// EnsambleDeColumnas.Combinaciones (Pu = −P, Mx = −M2, My = M3; x del motor sobre el eje local 2).
    /// Nombre: «C3 (N1) · COMB1 · abajo».
    /// </summary>
    public static List<DemandaDeInteraccion> DeColumna(BarraDelModelo columna, IEnumerable<CombinacionElegida> diseno, List<string> avisos)
    {
        ArgumentNullException.ThrowIfNull(columna);
        ArgumentNullException.ThrowIfNull(diseno);
        ArgumentNullException.ThrowIfNull(avisos);
        var salida = new List<DemandaDeInteraccion>();
        var quien = columna.Identificacion;

        if (columna.Tipo != TipoDeBarra.Columna)
        {
            avisos.Add($"{quien} no es vertical: «abajo» es su extremo de menor cota y «arriba» el otro.");
        }

        foreach (var d in diseno)
        {
            if (!columna.Fuerzas.TryGetValue(d.Nombre, out var renglones) || renglones.Count == 0)
            {
                avisos.Add($"{quien} no tiene resultados de «{d.Nombre}»: el diagrama va sin esa combinación.");
                continue;
            }

            foreach (var c in EnsambleDeColumnas.Combinaciones(columna, new[] { d }, false, avisos))
            {
                salida.Add(new DemandaDeInteraccion($"{quien} · {c.Nombre} · abajo", c.Pu, c.MuxInferior, c.MuyInferior));
                salida.Add(new DemandaDeInteraccion($"{quien} · {c.Nombre} · arriba", c.Pu, c.MuxSuperior, c.MuySuperior));
            }
        }

        return salida;
    }

    /// <summary>
    /// Las de un pier (muro de concreto armado), abajo y arriba, con la misma conversión (el eje 2 del
    /// pier a lo largo del muro es la x de la sección: My = M3 es el momento en el plano); en una
    /// combinación de varios valores, las ocho esquinas G ± S como en las columnas. Nombre:
    /// «M1 (N1) · COMB1 · abajo» o «M1 (N1) · SISMO (P+ Mx− My+) · arriba».
    /// </summary>
    public static List<DemandaDeInteraccion> DeMuro(PierDelModelo pier, IEnumerable<CombinacionElegida> diseno, List<string> avisos)
    {
        ArgumentNullException.ThrowIfNull(pier);
        ArgumentNullException.ThrowIfNull(diseno);
        ArgumentNullException.ThrowIfNull(avisos);
        var salida = new List<DemandaDeInteraccion>();
        var quien = pier.Identificacion;

        foreach (var d in diseno)
        {
            if (!pier.Fuerzas.TryGetValue(d.Nombre, out var renglones) || renglones.Count == 0)
            {
                avisos.Add($"{quien} no tiene resultados de «{d.Nombre}»: el diagrama va sin esa combinación.");
                continue;
            }

            var abajo = Extremo(renglones.Where(x => x.EnLaBase).ToList(), $"{quien} · {d.Nombre}", "abajo");
            var arriba = Extremo(renglones.Where(x => !x.EnLaBase).ToList(), $"{quien} · {d.Nombre}", "arriba");

            if (abajo.Count == 0)
            {
                avisos.Add($"{quien} no trae la fuerza de abajo («Bottom») de «{d.Nombre}».");
            }

            if (arriba.Count == 0)
            {
                avisos.Add($"{quien} no trae la fuerza de arriba («Top») de «{d.Nombre}».");
            }

            // Con las dos ubicaciones iguales (una o las ocho esquinas en cada una), van por pares, como las columnas.
            if (abajo.Count == arriba.Count)
            {
                for (var i = 0; i < abajo.Count; i++)
                {
                    salida.Add(abajo[i]);
                    salida.Add(arriba[i]);
                }
            }
            else
            {
                salida.AddRange(abajo);
                salida.AddRange(arriba);
            }
        }

        return salida;
    }

    /// <summary>Las demandas de un extremo del pier: una, o las ocho esquinas si hay varios renglones distintos.</summary>
    private static List<DemandaDeInteraccion> Extremo(List<FuerzaDePier> renglones, string prefijo, string lugar)
    {
        var salida = new List<DemandaDeInteraccion>();

        if (renglones.Count == 0)
        {
            return salida;
        }

        // En la convención del motor: Pu = −P, Mx = −M2, My = M3.
        var puMax = renglones.Max(x => -x.P);
        var puMin = renglones.Min(x => -x.P);
        var mxMax = renglones.Max(x => -x.M2);
        var mxMin = renglones.Min(x => -x.M2);
        var myMax = renglones.Max(x => x.M3);
        var myMin = renglones.Min(x => x.M3);

        if (renglones.Count == 1 || (puMax - puMin <= 1e-9 && mxMax - mxMin <= 1e-9 && myMax - myMin <= 1e-9))
        {
            salida.Add(new DemandaDeInteraccion($"{prefijo} · {lugar}", puMax, -renglones[0].M2, renglones[0].M3));
            return salida;
        }

        foreach (var sp in new[] { 1, -1 })
        {
            foreach (var sx in new[] { 1, -1 })
            {
                foreach (var sy in new[] { 1, -1 })
                {
                    salida.Add(new DemandaDeInteraccion($"{prefijo} (P{Signo(sp)} Mx{Signo(sx)} My{Signo(sy)}) · {lugar}",
                        EnsambleDeColumnas.Esquina(puMax, puMin, sp), EnsambleDeColumnas.Esquina(mxMax, mxMin, sx),
                        EnsambleDeColumnas.Esquina(myMax, myMin, sy)));
                }
            }
        }

        return salida;
    }

    private static string Signo(int s) => s > 0 ? "+" : "\u2212";

    /// <summary>Los campos de un renglón: por tabuladores, punto y coma o espacios (en ese orden de preferencia).</summary>
    private static List<string> Campos(string renglon, out bool porEspacios)
    {
        porEspacios = false;
        string[] partes;

        if (renglon.Contains('\t'))
        {
            partes = renglon.Split('\t');
        }
        else if (renglon.Contains(';'))
        {
            partes = renglon.Split(';');
        }
        else
        {
            porEspacios = true;
            partes = renglon.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        }

        var lista = partes.Select(p => p.Trim().Trim('"').Trim()).ToList();

        // Las columnas vacías del final (un tabulador de más) no cuentan.
        while (lista.Count > 0 && lista[^1].Length == 0)
        {
            lista.RemoveAt(lista.Count - 1);
        }

        return lista;
    }

    /// <summary>Un número con punto o coma decimal (ver el encabezado del archivo); falso si no lo es.</summary>
    internal static bool Numero(string campo, out double valor)
    {
        valor = 0;
        var s = new StringBuilder(campo.Length);

        foreach (var ch in campo)
        {
            switch (ch)
            {
                case '\u2212' or '\u2013':
                    s.Append('-');
                    break;
                case ' ' or '\u00A0' or '\u202F':
                    // Los espacios entre las cifras separan los miles («1 234,5»).
                    break;
                default:
                    s.Append(ch);
                    break;
            }
        }

        var t = s.ToString();

        if (t.Length == 0)
        {
            return false;
        }

        var comas = t.Count(c => c == ',');
        var puntos = t.Count(c => c == '.');

        if (comas > 0 && puntos > 0)
        {
            // El que va al último es el decimal; el otro, los miles.
            var decimalEsComa = t.LastIndexOf(',') > t.LastIndexOf('.');
            t = decimalEsComa ? t.Replace(".", string.Empty, StringComparison.Ordinal).Replace(',', '.') : t.Replace(",", string.Empty, StringComparison.Ordinal);

            if (t.Count(c => c == '.') > 1)
            {
                return false;
            }
        }
        else if (comas == 1)
        {
            t = t.Replace(',', '.');
        }
        else if (comas > 1)
        {
            t = t.Replace(",", string.Empty, StringComparison.Ordinal);
        }
        else if (puntos > 1)
        {
            t = t.Replace(".", string.Empty, StringComparison.Ordinal);
        }

        return double.TryParse(t, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, Inv, out valor)
               && double.IsFinite(valor);
    }

    private static string Recortar(string s) => s.Length <= 60 ? s : s[..57] + "…";
}
