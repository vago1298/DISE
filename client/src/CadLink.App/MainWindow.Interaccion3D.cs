using System.Globalization;
using System.Windows;
using CadLink.App.Models;
using CadLink.Cad;
using CadLink.Diseno.Concreto.Columnas;
using CadLink.Diseno.Graficos;

namespace CadLink.App;

// ============================================================================
//  DE LAS TABLAS DE SECCIONES AL DIAGRAMA DE INTERACCIÓN 3D
//
//  Tres puertas a la misma ventana (VentanaDiagramaInteraccion):
//    - «Rectangulares y circulares»: la fila elegida, con sus varillas donde las pone el dibujo;
//    - «Formas especiales»: la L, la T o el contorno escrito, con las varillas de GeometriaEspecial;
//    - «Muros de concreto armado»: un muro que se captura en la misma ventana.
//
//  LAS VARILLAS SALEN DE LAS MISMAS CUENTAS QUE EL DIBUJO. PosicionesDeLecho y
//  PosicionesLaterales son las que usan la vista previa, el 3D y el diamante; la circular repite la
//  de DibujarVistaPreviaCircular. Así el diagrama es el de la sección que se ve y se dibuja, no el
//  de otra parecida: la lección que ya costó con el diamante (CentrosDelDiamante) es que dos
//  cuentas de la misma geometría acaban discrepando.
//
//  Escrito desde cero para CadLink.
// ============================================================================

public partial class MainWindow
{
    private void OnDiagramaInteraccion(object sender, RoutedEventArgs e)
    {
        if (Seleccionada is not { } fila)
        {
            MessageBox.Show(this, "Elige primero una sección de la tabla.", AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (OrigenDeLaFila(fila, out var problema) is not { } origen)
        {
            MessageBox.Show(this, problema, AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        AbrirDiagrama(origen);
    }

    private void OnDiagramaInteraccionEspecial(object sender, RoutedEventArgs e)
    {
        if (EspecialElegida is not { } fila)
        {
            MessageBox.Show(this, "Elige primero una forma de la tabla.", AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var falta = fila.Falta();

        if (falta.Count > 0)
        {
            MessageBox.Show(this, "A la forma le falta: " + string.Join(", ", falta) + ".", AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var s = fila.AFormatoCad();
        var varillas = GeometriaEspecial.Varillas(s);

        if (s.Contorno.Count < 3 || varillas.Count == 0)
        {
            MessageBox.Show(this, "La forma no tiene contorno o varillas con que armar su superficie de interacción.", AppInfo.ProductName,
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var contorno = s.Contorno.Select(v => new PuntoXY(v.X, v.Y)).ToList();
        var barras = varillas.Select(v => new BarraDada(v.X, v.Y, v.DiamCm)).ToList();
        var ancho = s.Contorno.Max(v => v.X) - s.Contorno.Min(v => v.X);
        var alto = s.Contorno.Max(v => v.Y) - s.Contorno.Min(v => v.Y);

        AbrirDiagrama(new OrigenDelDiagrama
        {
            Titulo = $"{fila.Id} · {fila.Elemento} en {fila.Forma} · {ancho:0.#} × {alto:0.#} cm",
            Descripcion = $"{barras.Count} varillas · recubrimiento {s.RecubrimientoCm:0.#} cm (las varillas donde las pone el dibujo de la forma)",
            Seccion = (fc, fy) => SeccionesDelDiagrama.Poligonal(contorno, barras, fc, fy),
            Fc = FcDeLaFila(fila.Fc),
            BaseCm = ancho,
            AlturaCm = alto
        });
    }

    private void OnDiagramaMuroConcreto(object sender, RoutedEventArgs e) =>
        AbrirDiagrama(new OrigenDelDiagrama { Titulo = "Muro de concreto armado" });

    private void AbrirDiagrama(OrigenDelDiagrama origen)
    {
        // Sin ShowDialog: se puede tener abierta junto a la tabla, o dos para comparar secciones.
        new VentanaDiagramaInteraccion(origen, Tema.Oscuro, AppInfo.ProductName) { Owner = this }.Show();
    }

    /// <summary>La sección de una fila de «Rectangulares y circulares», con sus varillas donde las pone el dibujo.</summary>
    private static OrigenDelDiagrama? OrigenDeLaFila(SeccionConcretoRow s, out string problema)
    {
        problema = string.Empty;
        var rec = s.RecubrimientoCm;
        Varilla.TryDiametroCm(s.Estribo, out var de);
        var etiqueta = string.IsNullOrWhiteSpace(s.Id) ? s.Elemento : $"{s.Id} · {s.Elemento}";

        if (s.EsCircular)
        {
            var d = s.DiametroCm;

            if (d <= 0)
            {
                problema = "La sección es circular: pon el diámetro en la columna «Base cm».";
                return null;
            }

            if (s.NVarTotal < 3 || !Varilla.TryDiametroCm(s.DiamVarTotalEfectivo, out var dv) || dv <= 0)
            {
                problema = "La columna circular necesita al menos tres varillas con su diámetro.";
                return null;
            }

            // La misma cuenta de DibujarVistaPreviaCircular: del eje al paño, recubrimiento, zuncho y
            // media varilla; la primera arriba y luego en sentido antihorario.
            var radio = (d / 2) - rec - de - (dv / 2);

            if (radio <= 0)
            {
                problema = $"Con diámetro {d:0.#} cm, recubrimiento {rec:0.#} cm y zuncho de {de:0.##} cm no caben las varillas.";
                return null;
            }

            var n = s.NVarTotal;
            var barrasCirculares = Enumerable.Range(0, n)
                .Select(i => (Math.PI / 2) + (i * 2 * Math.PI / n))
                .Select(a => new BarraDada(radio * Math.Cos(a), radio * Math.Sin(a), dv))
                .ToList();
            var zuncho = s.EsZunchoHelicoidal;

            return new OrigenDelDiagrama
            {
                Titulo = $"{etiqueta} · Ø {d:0.#} cm",
                Descripcion = $"{n} varillas {s.DiamVarTotalEfectivo} · {(zuncho ? "zuncho" : "estribo")} {s.Estribo} · recubrimiento {rec:0.#} cm",
                Seccion = (fc, fy) => SeccionesDelDiagrama.Circular(d, barrasCirculares, fc, fy, zuncho),
                Fc = FcDeLaFila(s.Fc),
                BaseCm = d,
                AlturaCm = d,
                Circular = true
            };
        }

        if (s.BaseCm <= 0 || s.AlturaCm <= 0)
        {
            problema = "La sección necesita base y altura.";
            return null;
        }

        // LOS LECHOS COMPLETOS, como en CentrosDelDiamante: esquina e intermedias, arriba y abajo,
        // y las laterales.
        var posiciones = new List<(double X, double Y, double R)>();
        posiciones.AddRange(PosicionesDeLecho(s, s.NEsqSup, s.DiamEsqSup, de, rec, arriba: true, intermedio: false));
        posiciones.AddRange(PosicionesDeLecho(s, s.NIntSup, s.DiamIntSupEfectivo, de, rec, arriba: true, intermedio: true));
        posiciones.AddRange(PosicionesDeLecho(s, s.NEsqInf, s.DiamEsqInfEfectivo, de, rec, arriba: false, intermedio: false));
        posiciones.AddRange(PosicionesDeLecho(s, s.NIntInf, s.DiamIntInfEfectivo, de, rec, arriba: false, intermedio: true));
        posiciones.AddRange(PosicionesLaterales(s, de, rec));

        if (posiciones.Count == 0)
        {
            problema = "La sección no tiene varillas con diámetro: no hay con qué armar su superficie de interacción.";
            return null;
        }

        var barras = posiciones.Select(v => new BarraDada(v.X, v.Y, 2 * v.R)).ToList();
        var b = s.BaseCm;
        var h = s.AlturaCm;
        var area = barras.Sum(x => Math.PI * x.Diametro * x.Diametro / 4);

        return new OrigenDelDiagrama
        {
            Titulo = $"{etiqueta} · {b:0.#} × {h:0.#} cm",
            Descripcion = $"{barras.Count} varillas, As = {area:0.00} cm² · estribo {s.Estribo} · recubrimiento {rec:0.#} cm · base en x (eje local 2 de ETABS)",
            Seccion = (fc, fy) => SeccionesDelDiagrama.Rectangular(b, h, barras, fc, fy),
            Fc = FcDeLaFila(s.Fc),
            BaseCm = b,
            AlturaCm = h
        };
    }

    /// <summary>El f'c de la fila («250»); 250 si no se entiende.</summary>
    private static double FcDeLaFila(string? texto) =>
        double.TryParse((texto ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v > 0
            ? v
            : 250;
}
