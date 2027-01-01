using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using CadLink.Etabs;
using CadLink.Memorias.Calculo;
using CadLink.Memorias.Salida;

namespace CadLink.App;

// ============================================================================
//  «AGREGAR VISTAS DEL MODELO» Y «FIGURAS 3D: LÍNEAS / EXTRUIDO» EN EL PANEL DE LA SECCION DE LA MEMORIA (RONDA 25)
//
//  EL BOTON, debajo de «3. Figuras»: lee el modelo abierto en ETABS o SAP2000 (el programa elegido en la pestaña ETABS, con el modo de
//  conexion de siempre: EtabsConnection guarda las unidades al conectar y las regresa al cerrar) con el lector del plano y del visor 3D
//  (EtabsReader) y el tipo de cada material (MaterialesCsi), lo pasa a las piezas de la memoria (EscenaDelModelo.ParaLaMemoria) y, en
//  segundo plano, guarda el modelo en la carpeta de la memoria y hace las ocho figuras (VistasEnLaMemoria.Hacer); al final pone 2.1.1
//  y 2.2.1 con sus figuras (VistasEnLaMemoria.Poner, creandolas si faltan), guarda y rehace la vista previa UNA vez (MarcarCambio, como
//  cualquier cambio de la memoria). La linea de estado de la memoria dice en que va y, si algo falla (ETABS cerrado, sin modelo, un
//  miembro de la API que no responde), por que, en español. Volver a pulsarlo reemplaza el modelo y las figuras de CadLink.
//
//  RONDA 26: el mismo boton lee tambien los patrones de carga, los casos y las combinaciones (CargasCsi) y los guarda junto al modelo
//  (modelo\cargas.json): 2.1.2 pone sus combinaciones como la tabla de ETABS de la memoria modelo (EstadosDeCargaEnLaMemoria).
//
//  LA CASILLA «Figuras 3D» (solo en 2.3.3 y en 2.3.6 y 2.3.7, las secciones con figuras 3D de CadLink): como salen los modos y los
//  desplazamientos en la memoria. «Como en la vista de su hoja» (lo de siempre), «Líneas» o «Extruido»; se guarda en la memoria
//  (ProyectoMemoria.Figuras3D) y gana a lo escogido en la vista de la hoja.
//
//  Escrito desde cero para CadLink.
// ============================================================================

public partial class MainWindow
{
    /// <summary>Las secciones que llevan figuras 3D de CadLink (los modos y los desplazamientos): ahi se ve «Figuras 3D».</summary>
    private static readonly HashSet<string> ConFiguras3D = new(StringComparer.Ordinal) { "modos", "desplazamientos-els", "desplazamientos-colapso" };

    private bool _vistasEnCurso;

    /// <summary>Muestra «Figuras 3D» con lo de la memoria (al elegir una seccion; MostrarSeccion la llama).</summary>
    private void MostrarFiguras3D()
    {
        var s = _seccionActual;
        MemFiguras3DPanel.Visibility = s?.Plantilla is { } clave && ConFiguras3D.Contains(clave) ? Visibility.Visible : Visibility.Collapsed;
        var antes = _cargandoMemoria;
        _cargandoMemoria = true;

        try
        {
            MemFiguras3DCombo.SelectedIndex = _memoria?.Figuras3D switch
            {
                EstiloDeVista3D.Lineas => 1,
                EstiloDeVista3D.Extruido => 2,
                _ => 0,
            };
        }
        finally
        {
            _cargandoMemoria = antes;
        }
    }

    private void OnMemoriaFiguras3D(object sender, SelectionChangedEventArgs e)
    {
        if (_cargandoMemoria || _memoria is null)
        {
            return;
        }

        var nuevo = MemFiguras3DCombo.SelectedIndex switch
        {
            1 => EstiloDeVista3D.Lineas,
            2 => EstiloDeVista3D.Extruido,
            _ => null,
        };

        if (_memoria.Figuras3D == nuevo)
        {
            return;
        }

        _memoria.Figuras3D = nuevo;
        MarcarCambio();
        Estado(nuevo switch
        {
            EstiloDeVista3D.Lineas => "Las figuras 3D de la memoria (modos y desplazamientos) van con líneas.",
            EstiloDeVista3D.Extruido => "Las figuras 3D de la memoria (modos y desplazamientos) van extruidas: cada barra con su sección y cada muro y losa con su espesor.",
            _ => "Las figuras 3D de la memoria van como se escogió en la vista de su hoja.",
        });
    }

    private async void OnMemoriaAgregarVistasDelModelo(object sender, RoutedEventArgs e)
    {
        if (_vistasEnCurso)
        {
            return;
        }

        if (_memoria is null || _rutaMemoria is null)
        {
            Estado("Crea o abre primero una memoria: las vistas del modelo se guardan en su carpeta.");
            return;
        }

        var memoria = _memoria;
        var carpeta = CarpetaMemoria;
        var programa = NombreDestinoCsi;
        _vistasEnCurso = true;
        MemVistasDelModeloBoton.IsEnabled = false;
        Cursor = Cursors.Wait;

        try
        {
            Estado($"Leyendo el modelo de {programa}…");

            // Que la linea de estado se pinte antes de la lectura (que va en este hilo: la API de CSI es COM).
            await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.Background);
            CadLink.Memorias.Vista3D.ModeloParaVistas modelo;
            CadLink.Memorias.Vista3D.CargasDelModelo? cargas = null;
            var avisosDeCargas = new List<string>();

            using (var cx = new EtabsConnection { Destino = DestinoCsi })
            {
                cx.Conectar();
                var leido = EtabsReader.Leer(cx);
                Estado($"Leyendo los materiales del modelo de {cx.NombreDelDestino}…");
                await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.Background);
                var tipos = MaterialesCsi.Tipos(cx, leido.Elementos.Select(x => x.Material));
                var cuando = DateTime.Now.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture);
                modelo = EscenaDelModelo.ParaLaMemoria(leido, tipos, cuando);

                // Ronda 26: los patrones de carga, los casos y las combinaciones para 2.1.2 (CargasCsi: sin tocar las unidades). Si
                // falla, las vistas se agregan igual y la linea de estado dice por que no hay tablas.
                Estado($"Leyendo los estados de carga y las combinaciones de {cx.NombreDelDestino}…");
                await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.Background);

                try
                {
                    var l = CargasCsi.Leer(cx);
                    avisosDeCargas.AddRange(l.Avisos);
                    cargas = CadLink.Memorias.Vista3D.CargasDelModelo.De(cx.NombreDelDestino, cx.Modelo, cuando,
                        l.Patrones.Select(x => (x.Nombre, x.Tipo, x.PesoPropio)), l.Casos.Select(x => (x.Nombre, x.Tipo, x.SubTipo)),
                        l.Combinaciones.Select(x => (x.Nombre, x.Tipo, x.Terminos.Select(t => (t.Nombre, t.Factor)))));

                    if (!cargas.TieneAlgo)
                    {
                        avisosDeCargas.Add($"El modelo de {cx.NombreDelDestino} no trae patrones, casos ni combinaciones: 2.1.2 se queda como estaba.");
                        cargas = null;
                    }
                }
                catch (Exception ex) when (ex is EtabsException or System.Runtime.InteropServices.COMException or InvalidOperationException
                                               or System.Reflection.TargetInvocationException or InvalidCastException or ArgumentException)
                {
                    avisosDeCargas.Add($"No se pudieron leer los estados de carga de {cx.NombreDelDestino}: {ex.Message}");
                }
            }

            if (modelo.Piezas.Count == 0)
            {
                Estado($"El modelo de {programa} no trae barras, muros ni losas que dibujar: no se agregaron vistas. ¿Está abierto el modelo?");
                return;
            }

            // Las figuras, en segundo plano (unos segundos cada una); la memoria se toca despues, aqui.
            var avance = new Progress<string>(Estado);
            var hechas = await Task.Run(() => VistasEnLaMemoria.Hacer(carpeta, modelo, t => ((IProgress<string>)avance).Report(t), cargas));

            if (!ReferenceEquals(memoria, _memoria))
            {
                Estado("Se cambió de memoria mientras se hacían las vistas: no se agregaron.");
                return;
            }

            VistasEnLaMemoria.Poner(memoria, hechas);
            MostrarSeccion();
            MarcarCambio(refrescarLista: true);
            Estado(VistasEnLaMemoria.Mensaje(modelo, hechas.Resultado) + (avisosDeCargas.Count > 0 ? " " + string.Join(" ", avisosDeCargas) : string.Empty));
        }
        catch (Exception ex) when (ex is EtabsException or System.Runtime.InteropServices.COMException or InvalidOperationException or MissingMethodException
                                       or System.Reflection.TargetInvocationException or IOException or UnauthorizedAccessException or ArgumentException
                                       or InvalidDataException or InvalidCastException or NotSupportedException)
        {
            Estado($"No se pudieron agregar las vistas del modelo de {programa}: {ex.Message}");
        }
        finally
        {
            _vistasEnCurso = false;
            MemVistasDelModeloBoton.IsEnabled = true;
            Cursor = Cursors.Arrow;
        }
    }
}
