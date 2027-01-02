using System.Globalization;

namespace CadLink.Revit.Nucleo;

// ============================================================================
//  TENSORES DE VARILLA A COLUMNAS
//
//  Se eligen los tensores ya modelados -redondo liso, varilla roscada- y en cada punta se pone su
//  conexion a la columna (o a la viga) a la que llega. Aqui se decide todo lo que no necesita Revit:
//
//    1. QUE ES UN TENSOR. Una pieza recta, redonda y llena, mucho mas larga que gruesa. Su eje y su
//       diametro salen de sus vertices; que sea redonda, de que ninguno quede mas lejos del eje que
//       el radio; y que no sea un tubo, de su volumen.
//
//    2. COMO SE CONECTA. Los dos detalles usuales, con la varilla roscada en la punta y, del otro
//       lado de la placa, una RONDANA BISELADA -que asienta la tuerca a escuadra con el tensor
//       aunque este llegue inclinado-, la TUERCA y la CONTRATUERCA:
//         - POR EL ALMA: el tensor atraviesa la placa de la columna que encuentra en su camino, que
//           entre los patines es el alma. Es el detalle de las naves de marcos.
//         - A UNA PLACA SOLDADA: una placa con barreno, a escuadra con la columna, soldada con
//           filete por sus dos caras a la cara a la que llega el tensor. Va a la distancia justa
//           para que la tuerca y la punta no choquen con la columna.
//
//    3. HASTA DONDE LLEGA. La punta roscada termina un poco despues de la contratuerca. Un tensor
//       modelado de eje a eje de columna se pasaria de ahi; la capa de Revit lo ajusta si se pide.
//
//  Todo en METROS, en coordenadas del modelo.
// ============================================================================

/// <summary>Un tensor medido de su geometria: de punta a punta de su eje, y su diametro.</summary>
/// <param name="A">El centro de la punta 0.</param>
/// <param name="B">El centro de la punta 1.</param>
public sealed record TensorMedido(long Id, V3 A, V3 B, double DiametroM)
{
    public double Largo => (B - A).Largo;

    /// <summary>Unitario, de A hacia B.</summary>
    public V3 Eje => (B - A).Unitario();

    public V3 Punta(int extremo) => extremo == 0 ? A : B;

    /// <summary>Unitario: en esa punta, hacia fuera del tensor (hacia la columna).</summary>
    public V3 HaciaFuera(int extremo) => extremo == 0 ? -Eje : Eje;
}

/// <summary>
/// Lo que la capa de Revit encontro en la punta de un tensor: la placa de la columna -o de la viga-
/// que atraviesa su eje al seguir de largo.
/// </summary>
/// <param name="Nombre">Como se le dice en los avisos: «columna 123».</param>
/// <param name="Entrada">Donde el eje del tensor entra a la pieza, en la cara que mira al tensor.</param>
/// <param name="NormalEntrada">La normal de esa cara, hacia fuera de la pieza.</param>
/// <param name="Salida">Donde el eje sale del otro lado de esa placa.</param>
/// <param name="NormalSalida">La normal de la cara de salida, hacia fuera de la placa.</param>
/// <param name="EjeApoyo">Unitario, a lo largo de la columna o de la viga.</param>
/// <param name="LibreM">Del punto de salida a lo siguiente de la pieza que hay en el eje (el otro patin); infinito si no hay nada.</param>
public sealed record ApoyoDeTensor(
    long Pieza, string Nombre, V3 Entrada, V3 NormalEntrada, V3 Salida, V3 NormalSalida, V3 EjeApoyo,
    double LibreM = double.PositiveInfinity);

/// <summary>Como se conecta cada punta.</summary>
public enum ConexionTensor
{
    /// <summary>Una placa con barreno, a escuadra con la columna, soldada a su cara.</summary>
    PlacaSoldada,

    /// <summary>El tensor atraviesa la placa de la columna que encuentra (el alma).</summary>
    PorElAlma
}

/// <summary>Las opciones del cuadro de los tensores, con los valores usuales por omision.</summary>
public sealed class OpcionesTensor
{
    public ConexionTensor Conexion { get; set; } = ConexionTensor.PlacaSoldada;

    /// <summary>La placa soldada: 3/8".</summary>
    public double PlacaEspesorM { get; set; } = 0.375 * Tornilleria.Pulgada;

    /// <summary>El filete de la placa a la columna, por cada cara.</summary>
    public double SoldaduraM { get; set; } = Cordon.PorOmisionM;

    /// <summary>Que la pieza de Revit termine donde termina la rosca, despues de la contratuerca.</summary>
    public bool AjustarLargo { get; set; } = true;
}

/// <summary>
/// La conexion de una punta del tensor. Las piezas van a lo largo de <see cref="Direccion"/> desde
/// <see cref="Origen"/>, que es donde el eje cruza la cara en que se asienta la rondana.
/// </summary>
/// <param name="BiselNormal">La normal de la cara de asiento, hacia la tuerca: por ahi se corta la rondana biselada.</param>
/// <param name="Placa">La placa soldada; null si el tensor atraviesa la columna.</param>
/// <param name="FinM">Donde termina la rosca, a lo largo del eje desde <see cref="Origen"/>.</param>
/// <param name="AjusteM">
/// Lo que hay que alargar la pieza de Revit en esa punta para que termine en <see cref="FinM"/>:
/// negativo si hoy se pasa (modelada de eje a eje de columna), positivo si no llega.
/// </param>
public sealed record PuntaDeTensor(
    int Extremo, V3 Origen, V3 Direccion, IReadOnlyList<PiezaDePerno> Piezas, V3 BiselNormal,
    PlacaPieza? Placa, IReadOnlyList<CordonPieza> Cordones, double FinM, double AjusteM,
    string Rotulo, string RotuloPlaca, string RotuloSoldadura)
{
    /// <summary>Donde termina la rosca: hasta ahi se ajusta la pieza de Revit.</summary>
    public V3 Fin => Origen + (Direccion * FinM);
}

/// <summary>Las cuentas de los tensores.</summary>
public static class Tensores
{
    /// <summary>Hasta donde se busca la columna mas alla de la punta del tensor.</summary>
    public const double BuscarM = 0.6;

    /// <summary>Lo que se deja libre entre la tuerca y la columna.</summary>
    private const double HolguraM = 0.005;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>La llave de las conexiones de los tensores, sin su id: «CadLink|Tensor|».</summary>
    public static string Prefijo => $"{LlaveDetalle.Aplicacion}|{ClaseDetalle.Tensor}|";

    /// <summary>
    /// El tensor que forma ese solido, o null si no es una varilla: recta, redonda, llena y por lo
    /// menos quince veces mas larga que gruesa.
    /// </summary>
    /// <param name="puntos">Sus vertices, en metros.</param>
    /// <param name="volumenM3">Su volumen; cero si no se sabe.</param>
    /// <param name="ejeAproximado">La direccion de su linea de Revit, si la tiene; si no, cero y se saca de los vertices.</param>
    public static TensorMedido? Medir(long id, IReadOnlyList<V3> puntos, double volumenM3, V3 ejeAproximado)
    {
        if (puntos.Count < 8)
        {
            return null;
        }

        var a = ejeAproximado.Largo > 1e-9 ? ejeAproximado.Unitario() : MasLejanos(puntos);

        if (a.Largo < 0.5)
        {
            return null;
        }

        var (u, v) = Perpendiculares(a);
        double s0 = double.MaxValue, s1 = double.MinValue, x0 = double.MaxValue, x1 = double.MinValue;
        double y0 = double.MaxValue, y1 = double.MinValue;

        foreach (var p in puntos)
        {
            s0 = Math.Min(s0, p.Punto(a));
            s1 = Math.Max(s1, p.Punto(a));
            x0 = Math.Min(x0, p.Punto(u));
            x1 = Math.Max(x1, p.Punto(u));
            y0 = Math.Min(y0, p.Punto(v));
            y1 = Math.Max(y1, p.Punto(v));
        }

        var largo = s1 - s0;
        var dx = x1 - x0;
        var dy = y1 - y0;

        if (largo < 0.3 || dx < 0.004 || dy < 0.004 || Math.Abs(dx - dy) > 0.15 * Math.Max(dx, dy))
        {
            return null;
        }

        var diametro = (dx + dy) / 2;
        var cx = (x0 + x1) / 2;
        var cy = (y0 + y1) / 2;

        // Redonda: ningun vertice mas lejos del eje que el radio. Una solera o una barra cuadrada
        // tienen sus esquinas a 1.4 veces el medio lado.
        var lejos = puntos.Max(p => Math.Sqrt(Math.Pow(p.Punto(u) - cx, 2) + Math.Pow(p.Punto(v) - cy, 2)));

        if (lejos > 0.55 * diametro || largo < 15 * diametro)
        {
            return null;
        }

        // Llena: un tubo pesa mucho menos que la barra de su diametro.
        if (volumenM3 > 0 && volumenM3 < 0.75 * Math.PI * diametro * diametro / 4 * largo)
        {
            return null;
        }

        // El diametro de catalogo mas cercano, si esta a menos de un milimetro: lo que se lee de los
        // vertices de un circulo dibujado en tramos queda un poco corto.
        var cerca = Tornilleria.Diametros.OrderBy(x => Math.Abs(x - diametro)).First();

        if (Math.Abs(cerca - diametro) <= 0.001)
        {
            diametro = cerca;
        }

        var centro = (u * cx) + (v * cy);

        return new TensorMedido(id, centro + (a * s0), centro + (a * s1), diametro);
    }

    /// <summary>El angulo entre el tensor y la normal de la cara donde se asienta su tuerca, en grados.</summary>
    public static double Angulo(V3 direccion, V3 normal)
    {
        var c = Math.Abs(direccion.Unitario().Punto(normal.Unitario()));
        return Math.Acos(Math.Min(1, c)) * 180 / Math.PI;
    }

    /// <summary>El radio de la rondana biselada: el de la rondana plana, y no menos de 1.25 diametros.</summary>
    public static double RadioBiselada(MedidasTornillo m) => Math.Max(m.RondanaM / 2, 1.25 * m.DiametroM);

    /// <summary>La contratuerca: delgada, seis decimos de la tuerca.</summary>
    public static double AltoContratuerca(MedidasTornillo m) => 0.6 * m.TuercaM;

    /// <summary>
    /// La conexion de la punta <paramref name="extremo"/> del tensor con lo que la capa de Revit
    /// encontro al seguir su eje. Null si no se puede.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>La rondana biselada</b> se asienta en la cara de salida -la de la columna o la de la placa-
    /// y su cara de arriba queda a escuadra con el tensor: un cilindro a lo largo del eje cortado por
    /// el plano de esa cara, de 1/4" en su lado mas delgado. Con menos de 3° de inclinacion no hace
    /// falta, y va una rondana plana.
    /// </para>
    /// <para>
    /// <b>La placa soldada</b> va a escuadra con la columna, asi que el tensor la cruza con el mismo
    /// angulo con que se inclina respecto de la columna; si llega casi a escuadra con ella, la placa
    /// le quedaria de canto y se conecta por el alma. La distancia del barreno a la cara de la
    /// columna es la que deja la punta del tensor a 5 mm de ella, redondeada a los 5 mm de arriba; la
    /// placa sigue la distancia al borde de la tabla J3.4 mas lo que el barreno se alarga por ir
    /// inclinado.
    /// </para>
    /// </remarks>
    public static PuntaDeTensor? Punta(TensorMedido t, int extremo, ApoyoDeTensor a, OpcionesTensor o, List<string> avisos)
    {
        var m = Tornilleria.Medidas(t.DiametroM);
        var d = t.HaciaFuera(extremo);
        var nf = a.NormalEntrada.Unitario();
        var c = -nf.Punto(d);

        if (c < 0.05)
        {
            avisos.Add($"la punta {extremo + 1} no llega de frente a la {a.Nombre}; no se le puso conexion");
            return null;
        }

        var radio = RadioBiselada(m);
        var delgado = Math.Max(0.25 * Tornilleria.Pulgada, 0.4 * m.DiametroM);
        var contra = AltoContratuerca(m);
        var tipo = o.Conexion;

        // La placa va a escuadra con el apoyo: su normal es el eje del apoyo, sin lo que tenga
        // hacia la cara.
        var ejeEnCara = a.EjeApoyo - (nf * nf.Punto(a.EjeApoyo));

        if (tipo == ConexionTensor.PlacaSoldada && (ejeEnCara.Largo < 0.5 || Math.Abs(d.Punto(ejeEnCara.Unitario())) < 0.25))
        {
            avisos.Add($"la punta {extremo + 1} llega casi a escuadra con la {a.Nombre}: la placa le quedaria de canto; se conecto por el alma");
            tipo = ConexionTensor.PorElAlma;
        }

        V3 origen;
        V3 asiento;
        double cercana;
        PlacaPieza? placa = null;
        var cordones = new List<CordonPieza>();
        var rotuloPlaca = string.Empty;
        var rotuloSoldadura = string.Empty;

        if (tipo == ConexionTensor.PorElAlma)
        {
            // El tensor atraviesa la placa de la columna; la tuerca va en la cara de salida.
            asiento = a.NormalSalida.Unitario().Punto(d) > 0.05 ? a.NormalSalida.Unitario() : d;
            origen = a.Salida;
            cercana = -(a.Salida - a.Entrada).Largo;
        }
        else
        {
            var eje = ejeEnCara.Unitario();
            var haciaTuerca = eje.Punto(d) > 0 ? eje : -eje;
            var s = haciaTuerca.Punto(d);
            var tp = o.PlacaEspesorM;
            var alfa = Math.Acos(Math.Min(1, s));
            var pila = (radio * Math.Tan(alfa)) + delgado + m.TuercaM + contra + m.SobranteM;
            var aLoAncho = Math.Max(radio, m.RadioDeEsquinaM);

            // Del barreno a la cara: que la punta, con lo ancho de la tuerca, quede a 5 mm de la columna.
            var e = (c * ((tp / (2 * s)) + pila)) + (aLoAncho * Math.Sqrt(Math.Max(0, 1 - (c * c)))) + HolguraM;
            e = ArribaA5Mm(Math.Max(e, aLoAncho + HolguraM));

            var borde = Math.Max(m.BordeMinimoM, radio + HolguraM);
            var largo = ArribaA5Mm(e + borde + ((m.DiametroM / 2) * ((1 / s) - 1)));
            var ancho = ArribaA5Mm(2 * borde);

            var barreno = a.Entrada + (d * (-e / c));
            origen = barreno + (d * (tp / (2 * s)));
            asiento = haciaTuerca;
            cercana = -tp / s;

            // La placa: U de la cara hacia fuera, V a lo ancho, y su espesor hacia la tuerca.
            var ancha = haciaTuerca.Cruz(nf).Unitario();
            var esquina = barreno - (nf * e) - (haciaTuerca * (tp / 2)) - (ancha * (ancho / 2));

            rotuloPlaca = $"placa de {TextoMedida.Pulgadas(tp * 100)} x {Cm(ancho)} x {Cm(largo)} cm, barreno para el tensor de {m.Nombre}, soldada a la {a.Nombre}";
            placa = new PlacaPieza("placa de tensor", rotuloPlaca, esquina, nf, ancha,
                new List<(double U, double V)> { (0, 0), (largo, 0), (largo, ancho), (0, ancho) }, tp);

            rotuloSoldadura = $"filete de {Tornilleria.Mm(o.SoldaduraM)} mm por las dos caras de la placa del tensor a la {a.Nombre}";
            cordones.Add(new CordonPieza("soldadura", rotuloSoldadura, esquina, esquina + (ancha * ancho),
                nf, -haciaTuerca, o.SoldaduraM, false));
            cordones.Add(new CordonPieza("soldadura", rotuloSoldadura, esquina + (haciaTuerca * tp),
                esquina + (haciaTuerca * tp) + (ancha * ancho), nf, haciaTuerca, o.SoldaduraM, false));
        }

        // ---- Lo que va sobre la cara de asiento, a lo largo del eje ----
        var grados = Angulo(d, asiento);
        var piezas = new List<PiezaDePerno>();
        double tope;
        string rondana;

        if (grados < 3)
        {
            piezas.Add(new PiezaDePerno(ParteDePerno.Rondana, 0, m.RondanaEspesorM, 1, m.RondanaM));
            tope = m.RondanaEspesorM;
            rondana = "rondana";
        }
        else
        {
            var subida = radio * Math.Tan(grados * Math.PI / 180);
            tope = subida + delgado;
            piezas.Add(new PiezaDePerno(ParteDePerno.Biselada, -subida - 0.001, tope + subida + 0.001, 1, 2 * radio));
            rondana = $"rondana biselada a {grados.ToString("0", Inv)}°";

            if (grados > 60)
            {
                avisos.Add($"la punta {extremo + 1} llega a {grados.ToString("0", Inv)}° de la {a.Nombre}: una rondana biselada de mas de 60° no es comun; revisa el detalle");
            }
        }

        piezas.Add(new PiezaDePerno(ParteDePerno.Tuerca, tope, m.TuercaM, 1, m.EntreCarasM));
        piezas.Add(new PiezaDePerno(ParteDePerno.Tuerca, tope + m.TuercaM, contra, 1, m.EntreCarasM));

        var fin = tope + m.TuercaM + contra + m.SobranteM;

        // La punta roscada: desde antes de la placa -o desde donde termina hoy la pieza modelada, si
        // queda mas lejos- hasta pasar la contratuerca.
        var hoy = (t.Punta(extremo) - origen).Punto(d);
        var desde = Math.Min(cercana, hoy) - 0.02;
        piezas.Insert(0, new PiezaDePerno(ParteDePerno.Vastago, desde, fin - desde, 1, m.DiametroM));

        // Por el alma, la tuerca queda dentro de la columna: que no llegue a lo que sigue (el otro
        // patin, si el tensor entro por uno).
        if (tipo == ConexionTensor.PorElAlma && fin + HolguraM > a.LibreM)
        {
            avisos.Add($"en la punta {extremo + 1}, la tuerca choca con la {a.Nombre}: detras de la placa que atraviesa solo hay {Tornilleria.Mm(a.LibreM)} mm libres y pide {Tornilleria.Mm(fin + HolguraM)} mm; usa la placa soldada");
        }

        var rotulo = $"tensor Ø {m.Nombre}: {rondana}, tuerca y contratuerca, "
                     + (tipo == ConexionTensor.PorElAlma ? $"por el alma de la {a.Nombre}" : "en su placa soldada");

        return new PuntaDeTensor(extremo, origen, d, piezas, asiento, placa, cordones, fin, fin - hoy,
            rotulo, rotuloPlaca, rotuloSoldadura);
    }

    /// <summary>El eje de una pieza larga, de sus vertices: del centro de una punta al de la otra.</summary>
    /// <remarks>
    /// Los dos vertices mas lejanos dan casi el eje, pero de una orilla de una punta a la orilla
    /// contraria de la otra: torcido un diametro en todo el largo, y medido asi el ancho saldria del
    /// doble. Con esa direccion se apartan los vertices de cada punta y el eje va de centro a centro.
    /// </remarks>
    private static V3 MasLejanos(IReadOnlyList<V3> puntos)
    {
        var p = puntos[0];
        var q = puntos.OrderByDescending(x => (x - p).Largo).First();
        var r = puntos.OrderByDescending(x => (x - q).Largo).First();
        var a = (r - q).Unitario();

        var s = puntos.Select(x => x.Punto(a)).ToList();
        var (s0, s1) = (s.Min(), s.Max());
        var corte = 0.1 * (s1 - s0);

        V3 Centro(Func<double, bool> enLaPunta)
        {
            var de = puntos.Where((x, i) => enLaPunta(s[i])).ToList();
            return de.Aggregate(new V3(0, 0, 0), (acc, x) => acc + x) * (1.0 / de.Count);
        }

        var c0 = Centro(x => x <= s0 + corte);
        var c1 = Centro(x => x >= s1 - corte);

        return (c1 - c0).Largo > 1e-9 ? (c1 - c0).Unitario() : a;
    }

    /// <summary>Dos direcciones unitarias perpendiculares al eje y entre si.</summary>
    private static (V3 U, V3 V) Perpendiculares(V3 eje)
    {
        var n = eje.Unitario();
        var auxiliar = Math.Abs(n.Z) < 0.9 ? new V3(0, 0, 1) : new V3(1, 0, 0);
        var u = auxiliar.Cruz(n).Unitario();
        return (u, n.Cruz(u).Unitario());
    }

    private static double ArribaA5Mm(double m) => Math.Ceiling((m / 0.005) - 1e-9) * 0.005;

    private static string Cm(double m) => (m * 100).ToString("0.#", Inv);
}
