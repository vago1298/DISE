using CadLink.Revit.Nucleo;

namespace CadLink.Pruebas;

// ============================================================================
//  EL BOTON «TENSORES A COLUMNAS»: lo que decide sin Revit. Medir un tensor de sus vertices y
//  armar la conexion de cada punta: la placa soldada a la distancia justa, la rondana biselada a
//  escuadra con el tensor, la tuerca y la contratuerca, y cuanto hay que alargar o acortar la
//  pieza modelada para que termine en su rosca.
// ============================================================================

internal static partial class Programa
{
    private static void TensoresAColumnas()
    {
        Console.WriteLine();
        Console.WriteLine("-- Contraventeo: tensores de varilla a columnas --");

        const double p = Tornilleria.Pulgada;
        var y = new V3(0, 1, 0);
        var z = new V3(0, 0, 1);

        // ---- Medir: una varilla de 5/8" de 3 m, inclinada en el espacio ----
        var r = 0.625 * p / 2;
        var circulo = Enumerable.Range(0, 24)
            .Select(i => (X: r * Math.Cos(2 * Math.PI * i / 24), Y: r * Math.Sin(2 * Math.PI * i / 24)))
            .ToList();
        var eje = new V3(1, 0.3, 1).Unitario();
        var e1 = y.Cruz(eje).Unitario();
        var e2 = eje.Cruz(e1).Unitario();
        var origen = new V3(2, -1, 0.5);
        var varilla = Prisma(circulo, origen, e1, e2, 3.0);
        var t = Tensores.Medir(1, varilla.Puntos, varilla.Volumen, default);
        Check("una varilla se reconoce de sus vertices, sin su linea de Revit", t is not null);

        if (t is not null)
        {
            Casi("y su diametro se lee como el de catalogo: 5/8\"", t.DiametroM, 0.625 * p, 1e-12);
            Casi("de punta a punta", t.Largo, 3.0, 1e-9);
            Check("con su eje en la direccion de la varilla", Math.Abs(Math.Abs(t.Eje.Punto(eje)) - 1) < 1e-9);
            Check("y sus puntas en el centro de cada extremo",
                Math.Min((t.A - origen).Largo, (t.B - origen).Largo) < 1e-6);
        }

        var cuadrada = Prisma(new List<(double X, double Y)> { (0, 0), (0.016, 0), (0.016, 0.016), (0, 0.016) }, origen, e1, e2, 3.0);
        Check("una barra cuadrada no es un tensor", Tensores.Medir(2, cuadrada.Puntos, cuadrada.Volumen, default) is null);
        Check("un tubo tampoco: pesa menos que la barra llena", Tensores.Medir(3, varilla.Puntos, varilla.Volumen * 0.3, default) is null);
        var corta = Prisma(circulo, origen, e1, e2, 0.2);
        Check("ni un trozo corto", Tensores.Medir(4, corta.Puntos, corta.Volumen, default) is null);

        // ---- Una punta a 45°, a la cara de una columna en x = 0 ----
        // El tensor sube de (-3, 0, 0) y esta modelado hasta el eje de la columna, 10 cm dentro.
        var tensor = new TensorMedido(10, new V3(-3, 0, 0), new V3(0.1, 0, 3.1), 0.625 * p);
        var cara = new V3(0, 0, 3);
        var fuera = new V3(-1, 0, 0);
        var apoyo = new ApoyoDeTensor(7, "columna 7", cara, fuera, cara + new V3(0.0069, 0, 0.0069), -fuera, z);
        var avisos = new List<string>();
        var placa = Tensores.Punta(tensor, 1, apoyo, new OpcionesTensor(), avisos);
        Check("a placa soldada, con todo", placa?.Placa is not null && placa.Cordones.Count == 2 && avisos.Count == 0,
            string.Join("; ", avisos));

        if (placa?.Placa is { } pl)
        {
            Igual("la placa: 3/8\", 5 x 10 cm, por la distancia al borde de 5/8\"", pl.Rotulo,
                "placa de 3/8\" x 5 x 10 cm, barreno para el tensor de 5/8\", soldada a la columna 7");
            var barreno = placa.Origen - (placa.Direccion * (pl.Espesor / 2 / placa.Direccion.Punto(z)));
            Casi("el barreno a 7 cm de la columna, la medida justa redondeada a 5 mm", -barreno.X, 0.070, 1e-9);
            Check("la placa a escuadra con la columna (horizontal) y pegada a su cara",
                Math.Abs(pl.N.Z - 1) < 1e-9 && Math.Abs(pl.Vertices().Max(v => v.X)) < 1e-9);
            Check("y bajo el punto donde el eje llega a la columna", pl.Vertices().Max(v => v.Z) < 3.0);
            Igual("la tornilleria se dice como se pide", placa.Rotulo,
                "tensor Ø 5/8\": rondana biselada a 45°, tuerca y contratuerca, en su placa soldada");
            Check("la rondana biselada, la tuerca y la contratuerca, en ese orden, sobre la placa",
                placa.Piezas.Select(q => q.Parte).SequenceEqual(new[]
                    { ParteDePerno.Vastago, ParteDePerno.Biselada, ParteDePerno.Tuerca, ParteDePerno.Tuerca }));

            // Nada de la tuerca ni de la punta llega a la columna: el punto mas cercano del ultimo
            // disco queda a mas de 5 mm de su cara.
            var d = placa.Direccion;
            var punta = placa.Origen + (d * placa.FinM);
            var ancho = Math.Max(Tensores.RadioBiselada(Tornilleria.Medidas(0.625 * p)), Tornilleria.Medidas(0.625 * p).RadioDeEsquinaM);
            Check("y la punta con su tuerca queda a mas de 5 mm de la columna",
                punta.X + (ancho * Math.Sqrt(1 - (d.X * d.X))) < -0.005, $"{punta.X}");
            Casi("el tensor modelado de eje a eje se acorta hasta su contratuerca", placa.AjusteM,
                placa.FinM - ((tensor.B - placa.Origen).Punto(d)), 1e-12);
            Check("unos 17 cm", placa.AjusteM < -0.17 && placa.AjusteM > -0.18, $"{placa.AjusteM}");
            Check("los dos filetes corren a lo ancho de la placa, por sus dos caras",
                placa.Cordones.All(cc => Math.Abs((cc.P1 - cc.P0).Largo - 0.05) < 1e-9)
                && Math.Abs(placa.Cordones[0].P0.Z - placa.Cordones[1].P0.Z - (-pl.Espesor)) < 1e-9);
        }

        avisos.Clear();
        var alma = Tensores.Punta(tensor, 1, apoyo, new OpcionesTensor { Conexion = ConexionTensor.PorElAlma }, avisos);
        Igual("por el alma: la tuerca del otro lado del alma", alma?.Rotulo,
            "tensor Ø 5/8\": rondana biselada a 45°, tuerca y contratuerca, por el alma de la columna 7");
        Check("sin placa, y la rondana en la cara de salida", alma is not null && alma.Placa is null
            && Math.Abs(alma.Origen.X - 0.0069) < 1e-12 && Math.Abs(alma.BiselNormal.X - 1) < 1e-12);

        avisos.Clear();
        Tensores.Punta(tensor, 1, apoyo with { LibreM = 0.03 }, new OpcionesTensor { Conexion = ConexionTensor.PorElAlma }, avisos);
        Check("si detras del alma no cabe la tuerca, se dice", avisos.Any(a => a.Contains("choca", StringComparison.Ordinal)));

        // Un tensor horizontal que llega de frente: la placa le quedaria de canto, va por el alma,
        // y sin inclinacion basta una rondana plana.
        avisos.Clear();
        var horizontal = new TensorMedido(11, new V3(-3, 0, 3), new V3(0.1, 0, 3), 0.625 * p);
        var plano = Tensores.Punta(horizontal, 1, apoyo with { Entrada = new V3(0, 0, 3), Salida = new V3(0.0069, 0, 3) },
            new OpcionesTensor(), avisos);
        Check("un tensor a escuadra con la columna va por el alma, con rondana plana, y se dice",
            plano is not null && plano.Placa is null && plano.Rotulo.Contains(": rondana, tuerca", StringComparison.Ordinal)
            && avisos.Count == 1, plano?.Rotulo ?? string.Join("; ", avisos));

        avisos.Clear();
        var deLado = Tensores.Punta(new TensorMedido(12, new V3(0, -3, 3), new V3(0, 0.1, 3), 0.625 * p), 1, apoyo,
            new OpcionesTensor(), avisos);
        Check("uno que corre a lo largo de la cara no llega a ella: no se conecta, y se dice", deLado is null && avisos.Count == 1);
        Casi("el angulo entre el tensor y la cara", Tensores.Angulo(new V3(1, 0, 1), new V3(1, 0, 0)), 45, 1e-9);
    }
}
