namespace CadLink.Revit.Nucleo;

/// <summary>Una pieza que sale en el corte de cimentacion, medida en el corte (m, U a lo ancho, V hacia arriba desde el fondo de la zapata).</summary>
/// <param name="Que">«contratrabe», «muro» o «cadena».</param>
/// <param name="Texto">Su nota: «CONTRATRABE "CT-01"».</param>
public sealed record PiezaDeCimentacion(string Que, string Texto, double U0, double U1, double V0, double V1);

/// <summary>Una nota con su linea recta hasta lo que senala: el texto en (X, Y) y la punta en (PuntaX, PuntaY).</summary>
/// <param name="ALaIzquierda">El texto queda a la izquierda: su borde DERECHO va en X.</param>
public sealed record NotaDeCimentacion(string Texto, double X, double Y, double PuntaX, double PuntaY, bool ALaIzquierda);

/// <summary>Una cota en cadena: los puntos que se acotan, sobre una linea.</summary>
/// <param name="Horizontal">Mide a lo ancho (puntos en U); si no, a lo alto (puntos en V).</param>
/// <param name="En">Donde va la linea de cota: la V si es horizontal, la U si es vertical.</param>
public sealed record CotaDeCimentacion(bool Horizontal, double En, List<double> Puntos);

/// <summary>Lo que se dibuja en el corte de una zapata corrida, en metros del corte.</summary>
public sealed record PlanCorteCimentacion(
    double UMin, double UMax, double VMin, double VMax,
    List<List<(double U, double V)>> Terreno,
    List<(double U, double V)> Plantilla,
    double VTerreno,
    List<CotaDeCimentacion> Cotas,
    List<NotaDeCimentacion> Notas,
    (double U, double V) Titulo);

/// <summary>
/// EL CORTE DE CIMENTACION, como el de AutoCAD: la zapata corrida con su contratrabe, el muro de enrase
/// y la cadena de desplante (los pone el modelo), y encima lo que no es pieza -el terreno hasta su
/// nivel, la plantilla de concreto pobre, las cotas y las notas-. Origen: el fondo de la zapata, al
/// centro de su ancho.
/// </summary>
public static class PlanCimentacion
{
    /// <summary>Lo que se deja de terreno a cada lado de la zapata.</summary>
    public const double AireLado = 0.30;

    /// <summary>Lo que se separan las notas de la silueta.</summary>
    public const double AireNotas = 0.12;

    /// <param name="anchoM">El ancho de la zapata.</param>
    /// <param name="espesorM">Su peralte.</param>
    /// <param name="desplanteM">Del nivel del terreno al fondo de la zapata (lo escribe la persona).</param>
    /// <param name="plantillaM">El espesor de la plantilla, debajo de la zapata.</param>
    /// <param name="piezas">Lo que va encima de la zapata, de abajo arriba.</param>
    /// <param name="parrillas">Las notas de las parrillas: texto, la V de su capa y si es la de abajo.</param>
    public static PlanCorteCimentacion Plan(
        double anchoM, double espesorM, double desplanteM, double plantillaM,
        IReadOnlyList<PiezaDeCimentacion> piezas, IReadOnlyList<(string Texto, double V, bool Inferior)> parrillas)
    {
        var b2 = anchoM / 2;
        var vTerreno = Math.Max(desplanteM, espesorM);
        var vFondo = -plantillaM;

        // La silueta de lo que es concreto o muro, de abajo arriba: la zapata y lo que tiene encima.
        var capas = new List<(double U0, double U1, double V0, double V1)> { (-b2, b2, vFondo, espesorM) };
        capas.AddRange(piezas.OrderBy(p => p.V0).Select(p => (p.U0, p.U1, Math.Max(p.V0, espesorM), p.V1)));

        // El terreno: a cada lado, del fondo de la plantilla a su nivel, pegado a la silueta.
        List<(double, double)> Lado(bool izquierdo)
        {
            var borde = izquierdo ? -b2 - AireLado : b2 + AireLado;
            var res = new List<(double, double)> { (borde, vFondo) };
            var v = vFondo;

            foreach (var c in capas)
            {
                if (c.V1 <= v + 1e-6 || v >= vTerreno - 1e-6)
                {
                    continue;
                }

                var u = izquierdo ? c.U0 : c.U1;
                var v1 = Math.Min(c.V1, vTerreno);

                res.Add((u, v));
                res.Add((u, v1));
                v = v1;
            }

            // Si la silueta no llega al nivel del terreno (no hay muro), el terreno cierra sobre lo ultimo.
            if (v < vTerreno - 1e-6)
            {
                var u = izquierdo ? capas[^1].U0 : capas[^1].U1;
                res.Add((u, vTerreno));
            }

            res.Add((borde, vTerreno));
            return Limpia(res);
        }

        var terreno = new List<List<(double U, double V)>> { Lado(true), Lado(false) };
        var plantilla = new List<(double U, double V)> { (-b2, vFondo), (b2, vFondo), (b2, 0), (-b2, 0) };

        // Las cotas: abajo los volados y el ancho de lo de encima de la zapata, y el total; a la
        // izquierda la plantilla, la zapata y hasta el terreno, y el total.
        var cotas = new List<CotaDeCimentacion>();
        var tallo = piezas.OrderBy(p => p.V0).FirstOrDefault();
        var anchos = new List<double> { -b2 };

        if (tallo is not null && tallo.U0 > -b2 + 0.005 && tallo.U1 < b2 - 0.005)
        {
            anchos.Add(tallo.U0);
            anchos.Add(tallo.U1);
        }
        else if (tallo is not null && Math.Abs(tallo.U0 + b2) < 0.005 && tallo.U1 < b2 - 0.005)
        {
            anchos.Add(tallo.U1);   // lindero: la contratrabe al ras de un lado
        }
        else if (tallo is not null && Math.Abs(tallo.U1 - b2) < 0.005 && tallo.U0 > -b2 + 0.005)
        {
            anchos.Add(tallo.U0);
        }

        anchos.Add(b2);

        var vCotas = vFondo - 0.10;
        cotas.Add(new CotaDeCimentacion(true, vCotas, anchos));

        if (anchos.Count > 2)
        {
            cotas.Add(new CotaDeCimentacion(true, vCotas - 0.08, new List<double> { -b2, b2 }));
        }

        var uCotas = -b2 - AireLado - 0.08;
        var altos = new List<double>();

        if (plantillaM > 0.001)
        {
            altos.Add(vFondo);
        }

        altos.Add(0);
        altos.Add(espesorM);

        if (vTerreno > espesorM + 0.005)
        {
            altos.Add(vTerreno);
        }

        cotas.Add(new CotaDeCimentacion(false, uCotas, altos));

        if (altos.Count > 2)
        {
            cotas.Add(new CotaDeCimentacion(false, uCotas - 0.10, new List<double> { altos[0], altos[^1] }));
        }

        // Las notas: las piezas a la izquierda, las parrillas una a cada lado, sin encimarse.
        var notas = new List<NotaDeCimentacion>();
        var uIzq = -b2 - AireNotas;
        var uDer = b2 + AireNotas;
        var ocupadas = new List<(bool Izq, double Y)>();

        double Libre(bool izq, double y)
        {
            while (ocupadas.Any(o => o.Izq == izq && Math.Abs(o.Y - y) < 0.07))
            {
                y += 0.07;
            }

            ocupadas.Add((izq, y));
            return y;
        }

        var izqPiezas = true;

        foreach (var p in piezas.OrderByDescending(p => p.V0))
        {
            var punta = (U: izqPiezas ? p.U0 + Math.Min(0.03, (p.U1 - p.U0) / 4) : p.U1 - Math.Min(0.03, (p.U1 - p.U0) / 4),
                         V: (p.V0 + Math.Min(p.V1, vTerreno + 0.5)) / 2);
            var y = Libre(izqPiezas, punta.V + 0.05);
            notas.Add(new NotaDeCimentacion(p.Texto, izqPiezas ? Math.Min(uIzq, p.U0 - AireNotas) : Math.Max(uDer, p.U1 + AireNotas),
                y, punta.U, punta.V, izqPiezas));
            izqPiezas = !izqPiezas;
        }

        foreach (var (texto, v, inferior) in parrillas)
        {
            var izq = inferior;
            var punta = (U: izq ? -b2 / 2 : b2 / 2, V: v);
            var y = Libre(izq, espesorM + 0.12);
            notas.Add(new NotaDeCimentacion(texto, izq ? uIzq : uDer, y, punta.U, punta.V, izq));
        }

        var vArriba = Math.Max(vTerreno, piezas.Count == 0 ? espesorM : piezas.Max(p => p.V1)) + 0.15;

        return new PlanCorteCimentacion(
            uCotas - 0.25, b2 + AireLado + 0.60, vCotas - 0.45, vArriba,
            terreno, plantilla, vTerreno, cotas, notas, (0, vCotas - 0.20));
    }

    /// <summary>Quita los puntos repetidos seguidos.</summary>
    private static List<(double, double)> Limpia(List<(double, double)> p)
    {
        var res = new List<(double, double)>();

        foreach (var q in p)
        {
            if (res.Count == 0 || Math.Abs(res[^1].Item1 - q.Item1) + Math.Abs(res[^1].Item2 - q.Item2) > 1e-6)
            {
                res.Add(q);
            }
        }

        return res;
    }

    /// <summary>«VAR #3C ZAPATAS» o «#3» da «VAR #3C»; sin numero, el nombre como esta.</summary>
    public static string Varilla(string nombreDelTipo)
    {
        var m = System.Text.RegularExpressions.Regex.Match(nombreDelTipo ?? string.Empty, @"#\s*(\d+(?:[.,]\d+)?)");
        return m.Success ? $"VAR #{m.Groups[1].Value}C" : (nombreDelTipo ?? string.Empty).Trim();
    }

    /// <summary>La nota de una parrilla: «PARRILLA INFERIOR» y un renglon por capa, «VAR #3C @ 15 cm TRANSVERSAL».</summary>
    public static string NotaParrilla(bool inferior, IEnumerable<(string Varilla, double SeparacionM, bool Longitudinal)> capas)
    {
        var renglones = capas
            .OrderBy(c => c.Longitudinal)
            .Select(c => $"{c.Varilla} @ {c.SeparacionM * 100:0.#} cm {(c.Longitudinal ? "LONGITUDINAL" : "TRANSVERSAL")}");

        return (inferior ? "PARRILLA INFERIOR" : "PARRILLA SUPERIOR") + "\r" + string.Join("\r", renglones);
    }
}
