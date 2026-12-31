# CadLink

Aplicación de escritorio para Windows que conecta **Excel · ETABS · AutoCAD**, con
licenciamiento de dos niveles: **gratis para las PCs de la oficina**, **de paga por
suscripción para clientes externos**.

> ## ⚠️ CORRECCIÓN PENDIENTE EN EL MODELO DE DATOS
>
> La primera versión de este andamiaje se construyó por error suponiendo **ETAP**
> (análisis de sistemas eléctricos) en lugar de **ETABS** (análisis estructural
> de edificios, de CSI). Son programas distintos de dominios distintos.
>
> **Consecuencia:** las pestañas de datos actuales (Buses, Transformadores,
> Cables, Cargas eléctricas) **son del dominio equivocado** y hay que
> reemplazarlas por las estructurales (nudos, marcos, vigas, columnas, losas,
> combinaciones de carga, armado, etc.), según lo que hagan las macros reales.
>
> **Lo que NO se afecta y sigue siendo válido al 100%:**
> todo el licenciamiento (servidor, huella de hardware, firma RSA, tiers interno
> y comercial, gracia sin conexión, revocación), el splash con el logo, la
> pantalla de activación, el estilo de las pestañas y el arranque de la
> aplicación. Es la mayor parte del trabajo y es independiente del dominio.
>
> **Nota técnica sobre ETABS:** a diferencia de ETAP, ETABS no se controla por
> API REST sino por su **CSI OAPI**, una interfaz COM/.NET. Se agrega una
> referencia a `ETABSv1.dll` desde la carpeta de instalación de ETABS
> (habitualmente `C:\Program Files\Computers and Structures\ETABS 2x\`) y se usan
> las interfaces `cOAPI` y `cSapModel`. Los nombres de los métodos son los mismos
> que en VBA, así que las macros existentes se traducen a C# de forma casi
> mecánica. Referencias:
> [CSI Developer](https://www.csiamerica.com/developer) ·
> [wiki de CSI](https://web.wiki.csiamerica.com/wiki/x/2dwe)
> *(contenido reformulado para cumplir con las restricciones de licencia de las fuentes)*

Un solo ejecutable atiende a todos. Lo que cambia es el nivel de licencia que el
servidor asigna a cada equipo. Ver [`docs/arquitectura-licenciamiento.md`](docs/arquitectura-licenciamiento.md)
para el diseño completo y sus límites.

---

## Estado del proyecto

Antes de invertir tiempo, ten claro qué está listo y qué no:

| Componente | Estado |
|---|---|
| Servidor de licencias (activación, renovación, revocación, webhooks de pago) | ✅ Completo |
| Módulo de licenciamiento del cliente (huella, firma RSA, cache, gracia offline) | ✅ Completo |
| Splash con logo + validación al arrancar | ✅ Completo |
| Pantalla de activación (interna automática / externa con clave) | ✅ Completo |
| Ventana principal con pestañas estilo Excel y cuadrículas editables | ✅ Completo |
| Validación de conectividad y vista previa del unifilar | ✅ Completo |
| Columnas calculadas (kVA, corriente, ampacidad total) | ✅ Completo |
| Conexión a AutoCAD por COM (`AcadConnection`) | ✅ Completo |
| **Una sola barra arriba**: menú y botones en la misma fila, con Ctrl+G / Ctrl+A / Ctrl+N | ✅ Completo |
| **Tema claro u oscuro** con los colores de STRUCTURAL DESIGN, con botón en la barra y recordado entre sesiones | ✅ Completo |
| Dibujar la planta estructural en AutoCAD (`PlantaDrawer`) | ✅ Completo |
| **Columna circular**, elegida en la columna *Elemento* | ✅ Completo |
| **Zuncho helicoidal o en anillos**, a elección del usuario | ✅ Completo |
| **Gancho sísmico del zuncho** a 135° sobre una varilla, con la cola en el núcleo | ✅ Completo |
| **El corte insertado junto al alzado lleva sus llamadas de varillas** | ✅ Completo |
| Alzados y bloques a **1 m** sobre la sección más alta | ✅ Completo |
| Vista previa con fondo azul, igual para las dos formas | ✅ Completo |
| **Rótulo del alzado debajo del bloque insertado y de sus cotas** | ✅ Completo |
| Zuncho en contorno o macizo según el estilo de la sección | ✅ Completo |
| Zuncho en contorno **con el ancho de la varilla** y sin picos en las crestas | ✅ Completo |
| Varillas recortadas donde el zuncho pasa por delante | ✅ Completo |
| Hoja con paneles inmovilizados y color por grupo de columnas | ✅ Completo |
| **Importar desde Excel** | ⛔ Retirado de la interfaz — ver `docs/macro-secciones-concreto.md` §1 |
| **Motor de dibujo en AutoCAD** | 🚧 En proceso — decidida la ruta A (COM) |
| **Lectura de ETABS (CSI OAPI)** | ✅ Completo — `EtabsConnection` por ProgID `CSI.ETABS.API.ETABSObject` |
| **Lectura de SAP2000** | 🚧 En proceso — CSI comparte la OAPI, así que es el mismo lector con otro ProgID |
| **Exportar a Revit por IFC** | ✅ Completo, sin probar en Revit real — ver [`docs/exportar-a-revit.md`](docs/exportar-a-revit.md) |
| **Complemento propio para Revit**, con cuadro de mapeo sección → familia | ✅ Núcleo completo y probado; la capa de la Revit API sin ejecutar — ver [`docs/complemento-revit.md`](docs/complemento-revit.md) |
| **Conexiones de acero desde el libro de Excel** (NTC-Acero 2023): se leen sus hojas y se dibujan en AutoCAD y se modelan en Revit | ✅ Lector y piezas probados con un libro real; el dibujo en AutoCAD y la capa de la Revit API sin ejecutar — ver [`docs/conexiones-del-libro.md`](docs/conexiones-del-libro.md) |
| **Memorias de cálculo**: las 9 hojas de cálculo de la empresa como capítulos que se agregan y numeran solos, vista previa en vivo con Excel, exportar a Word editable y a Excel | ✅ Núcleo probado en Linux con los libros reales (`tools/prueba-memorias`); la pestaña WPF sin ejecutar — ver [`docs/memorias-de-calculo.md`](docs/memorias-de-calculo.md) |
| **MDOC Viento 2020 dentro de CadLink** (pestaña «Viento (CFE 2020)»), con su reporte entrando solo a la memoria | ✅ Modo embebido probado (`mdoc-viento/tests`, 108 pruebas); el WebView2 sin ejecutar |

Los pendientes están marcados en el código con el comentario
`PENDIENTE DE IMPLEMENTAR`.

## Las macros originales

Están analizadas línea por línea. Estos dos documentos son la **especificación
del port**, incluyendo los errores detectados en el código actual:

| Macro | Líneas | Documento |
|---|---|---|
| `SECCIONES ESTRUCTURALES COTAS Y ROTULOS V3` | ~2.500 | [`docs/macro-secciones-concreto.md`](docs/macro-secciones-concreto.md) |
| `PLANOS ESTRUCTURALES` (v50) | ~5.000 | [`docs/macro-plantas-etabs.md`](docs/macro-plantas-etabs.md) |
| `ALZADOS V2` | ~1.900 | [`docs/comparacion-macro-alzados.md`](docs/comparacion-macro-alzados.md) — **cotejo rutina por rutina contra el código real** |

> ⚠️ **El cotejo de `ALZADOS V2` encontró un defecto numérico en el port.** La tabla
> de diámetros de varilla estaba redondeada y el `#2` estaba mal: 0.60 cm en lugar
> de 0.635, lo que daba un **área un 12 % baja** y con ella una cuantía baja, que es
> del lado inseguro. Corregido al nominal exacto (`n/8` de pulgada). Detalle en
> [`docs/comparacion-macro-alzados.md`](docs/comparacion-macro-alzados.md) §1.

**Decisión de arquitectura:** el motor de dibujo va por **COM**, no por plugin
nativo. Razones y consecuencias en
[`docs/decision-ruta-a-com.md`](docs/decision-ruta-a-com.md).

> ### Estado de compilación
>
> | Proyecto | ¿Compilado? |
> |---|---|
> | `CadLink.Cad` | ✅ `dotnet build` limpio, 0 avisos |
> | `CadLink.Etabs` | ✅ `dotnet build` limpio, 0 avisos |
> | `CadLink.Licensing` | ⛔ No se pudo: necesita dos paquetes de NuGet y el entorno donde se escribió no tiene salida a internet |
> | `CadLink.App` | ⛔ No se pudo: depende de `CadLink.Licensing`, y WPF además pide `EnableWindowsTargeting` fuera de Windows |
>
> De los dos que no compilan se comprobó lo que se puede comprobar sin compilar:
> XAML bien formado, **cero errores de sintaxis** de C# (analizados con Roslyn), y
> las validaciones estáticas de `tools/validar.py`, que revisan justo los errores
> que un compilador no ve. Aun así, **espera tener que corregir algún detalle menor
> de `CadLink.App` la primera vez que compiles en Windows**: un error de nombre o de
> tipo en ese proyecto no lo caza nada de lo anterior.
>
> Y ya pasó una vez, así que queda escrito: `MainWindow.Acero.cs` escribía `new Path`
> para la figura de la vista previa de acero, y en Windows eso es
> `error CS0104: 'Path' es una referencia ambigua` —`System.Windows.Shapes.Path` contra
> `System.IO.Path`, que este proyecto trae como *using* global—. El análisis sintáctico
> no lo ve, porque para verlo hay que resolver los tipos de verdad. Se arregló con los
> alias `Path` y `FormaPath`, y se escribió
> [`tools/verificar_ambiguedades.py`](tools/verificar_ambiguedades.py), que recorre los
> cuatro proyectos, calcula qué *namespaces* tiene a la vista cada archivo —incluidos los
> globales del `.csproj`— y falla si alguno escribe a secas un nombre que está definido en
> dos de ellos sin alias que lo resuelva. El propio script se prueba contra el código tal
> como estaba cuando no compilaba.
>
> El servidor en Python sí fue verificado con Python 3.11.

---

## Requisitos

**Servidor de licencias** (puede correr en Linux, Windows o macOS)
- Python **3.11 a 3.13** recomendado. Con uno más nuevo también funciona —las
  dependencias van por rangos, así que pip elige la versión que tenga compilada para tu
  Python—, pero si acaba de salir puede que sus librerías todavía no estén listas: en ese
  caso instala 3.13 y `1-instalar-servidor.bat` lo prefiere solo.

**Aplicación cliente** (solo Windows)
- Windows 10 o 11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) **o más nuevo**. La
  aplicación apunta a `net8.0-windows` pero lleva `RollForward=LatestMajor`, así que corre
  con el motor que haya instalado: en una PC con solo .NET 10 arranca igual.
- Visual Studio 2022 con la carga de trabajo *.NET desktop development* (opcional;
  también funciona todo desde la línea de comandos)

---

## Paso 1 — Levantar el servidor de licencias

```bash
cd server

# Entorno virtual
python -m venv .venv
# Windows:
.venv\Scripts\activate
# Linux/macOS:
source .venv/bin/activate

pip install -r requirements.txt
```

### Generar las llaves de firma

```bash
python scripts/generate_keys.py
```

Esto crea `keys/private.pem` y `keys/public.pem`, y te imprime en pantalla el
bloque de la llave pública que necesitarás en el paso 2.

> 🔑 **La llave privada es el activo más crítico de todo el sistema.** Quien la
> tenga puede emitir licencias válidas y tu esquema de cobro deja de valer. Nunca
> la subas a Git (ya está en `.gitignore`), respáldala en un lugar seguro y
> restringe quién puede leerla en el servidor.

### Configurar

```bash
# Windows:
copy .env.example .env
# Linux/macOS:
cp .env.example .env
```

Edita `.env`. Para la primera prueba local basta con esto:

```ini
ORG_NAME="Ingeniería MiEmpresa, S.A. de C.V."
ADMIN_API_KEY="una-clave-larga-y-aleatoria-que-tu-elijas"
INTERNAL_DOMAIN_SID=""      # vacío por ahora
ALLOW_AUTO_TRIAL=true
```

Genera una `ADMIN_API_KEY` decente con:

```bash
python -c "import secrets; print(secrets.token_urlsafe(48))"
```

### Arrancar

```bash
uvicorn app.main:app --reload --port 8000
```

Comprueba que responde:

- http://localhost:8000/health → `{"status":"ok", ...}`
- http://localhost:8000/docs → interfaz interactiva para probar todos los endpoints

En `/docs`, para usar los endpoints `/admin/*`, pulsa **Authorize** (arriba a la
derecha), pega tu `ADMIN_API_KEY` y acepta. Queda puesta en los nueve endpoints de
administración mientras dure la sesión del navegador.

> Por debajo sigue siendo la cabecera `X-Admin-Key`, la misma que usan los scripts y
> los ejemplos de `curl` de más abajo: lo que cambió es que ahora la documentación la
> pide una sola vez en lugar de endpoint por endpoint.

---

## Paso 2 — Embeber la llave pública en el cliente

Abre `client/src/CadLink.Licensing/EmbeddedPublicKey.cs` y reemplaza el bloque
marcador por el contenido de `server/keys/public.pem`:

```csharp
public const string Pem = """
    -----BEGIN PUBLIC KEY-----
    MIIBIjANBgkqhkiG9w0BAQEFAAOCAQ8AMIIBCgKCAQEA...
    ...
    -----END PUBLIC KEY-----
    """;
```

Si te olvidas de este paso, la aplicación falla al arrancar con un mensaje
explícito. Es deliberado: es mejor un error ruidoso que un binario que acepte
cualquier token.

---

## Paso 3 — Configurar y ejecutar el cliente

Para pruebas locales, edita `client/src/CadLink.App/AppInfo.cs`:

```csharp
public const string LicenseServerUrl = "http://localhost:8000";
```

Y personaliza tu marca en el mismo archivo:

```csharp
public const string ProductName = "CadLink";                    // nombre de tu producto
public const string CompanyName  = "MiEmpresa, S.A. de C.V.";    // tu razón social
public const string SupportEmail = "soporte@miempresa.com";
```

> En producción la URL **debe** ser `https://`. Sin TLS, cualquiera en la red
> puede interceptar y suplantar las respuestas del servidor de licencias.

### Reemplazar el logo

`client/src/CadLink.App/Assets/logo.png` es un marcador de posición generado
automáticamente —la sección de un perfil I— con `tools/make_placeholder_logo.py`.
Pon ahí el logo real de tu empresa: PNG con fondo transparente, mínimo 512×512
px. Queda **embebido en el ejecutable**, así que nadie puede sustituirlo para
cambiar la marca del programa.

El icono del ejecutable es aparte, y sale del mismo dibujo:
`tools/make_icon.py` arma `Assets\app.ico` con las siete medidas que Windows usa.

### Compilar y ejecutar

```powershell
cd client
dotnet restore
dotnet build
dotnet run --project src\CadLink.App
```

O abre `client\CadLink.sln` en Visual Studio y presiona **F5**.

Al arrancar verás el splash con tu logo, y como el equipo es desconocido para el
servidor recibirá una **licencia de prueba de 30 días**.

---

## Paso 4 — Probar los tres niveles de licencia

### A. Prueba gratuita (comportamiento por defecto)

Ya lo viste en el paso 3. Nota que en la pestaña **Secciones Concreto** los botones
de *Generar dibujo* y *Generar alzados* están deshabilitados, igual que el de
*Dibujar en AutoCAD*: la prueba no incluye exportación. Eso se configura en
`server/app/tokens.py`, función `features_for`.

### B. Licencia interna gratuita (PCs de tus trabajadores)

**Opción 1 — Con Active Directory (automático, recomendado si tienes dominio)**

Obtén el SID de tu dominio en cualquier PC unida a él:

```powershell
(Get-ADDomain).DomainSID.Value
```

Si no tienes las herramientas RSAT instaladas:

```powershell
wmic useraccount where "localaccount=0" get sid
```

Toma el prefijo `S-1-5-21-x-y-z` (los tres bloques largos, sin el último número
que identifica al usuario) y ponlo en `.env`:

```ini
INTERNAL_DOMAIN_SID="S-1-5-21-1234567890-1234567890-1234567890"
INTERNAL_SEATS=30
```

Reinicia el servidor. Ahora **cualquier PC de tu dominio se activa sola**, sin
que el trabajador escriba nada. `INTERNAL_SEATS` es tu tope de seguridad: si se
excede, el servidor deja de regalar licencias y lo registra en la bitácora.

**Opción 2 — Sin Active Directory (lista blanca manual)**

Deja `INTERNAL_DOMAIN_SID` vacío. En la PC del trabajador, abre la aplicación,
ve a la pestaña **Licencia** y pulsa *Copiar huella*. Con esa huella:

```bash
python scripts/register_machine.py \
    --url http://localhost:8000 \
    --key "TU_ADMIN_API_KEY" \
    --fingerprint a3f1c2... \
    --note "Laptop de Juan Pérez - Proyectos"
```

El trabajador pulsa *Revalidar ahora* y su equipo pasa a licencia interna. Para
una oficina de 10–30 equipos es perfectamente manejable, y es la opción más
segura de las dos.

### C. Suscripción de paga (clientes externos)

Emite una licencia desde `/docs` (endpoint `POST /admin/licenses`) o por línea de
comandos:

```bash
curl -X POST http://localhost:8000/admin/licenses \
  -H "X-Admin-Key: TU_ADMIN_API_KEY" \
  -H "Content-Type: application/json" \
  -d '{"org_name":"Constructora del Norte","plan":"ANNUAL","seats":3,"contact_email":"ing@cliente.com"}'
```

Planes disponibles: `MONTHLY` (30 días), `SEMIANNUAL` (182 días), `ANNUAL` (365 días).

La respuesta trae la clave, con formato `XXXX-XXXX-XXXX-XXXX` (sin las letras
I, O ni los dígitos 0, 1, para que se pueda dictar por teléfono sin confusiones).
Se la entregas al cliente y él la escribe en la pantalla de activación.

Para simular el vencimiento y verificar que el bloqueo funciona:

```bash
curl -X POST "http://localhost:8000/admin/licenses/XXXX-XXXX-XXXX-XXXX/status?new_status=CANCELLED" \
  -H "X-Admin-Key: TU_ADMIN_API_KEY"
```

### Las PCs de la oficina no ven el servidor

Es el tropiezo más común, y casi siempre es una de estas dos cosas. El equipo puede estar
dado de alta como `INTERNAL` y aun así quedarse en la prueba de 30 días: si la aplicación
no puede **preguntar**, no hay licencia que recibir.

**1. `localhost` en la PC del trabajador apunta a la PC del trabajador.**

En `cadlink.config.json` de cada equipo, `servidorLicencias` tiene que ser la dirección
del equipo **donde corre el servidor**, no `localhost`:

```json
"servidorLicencias": "http://192.168.1.50:8000",
```

La dirección exacta la imprime `2-iniciar-servidor.bat` al arrancar, y también:

```bash
cd server
python scripts/mi_direccion.py
```

**2. El servidor tiene que escuchar en la red y el puerto tiene que estar abierto.**

`2-iniciar-servidor.bat` ya arranca con `--host 0.0.0.0`, que es lo que permite que otros
equipos entren. Si aun así no responde, es el firewall de Windows del equipo servidor. En
una ventana de comandos **como administrador**:

```bat
netsh advfirewall firewall add rule name="CadLink licencias" dir=in action=allow protocol=TCP localport=8000
```

**Cómo saber cuál de las dos es.** Desde el navegador **de la PC del trabajador**, abre
`http://192.168.1.50:8000/health` (con la IP de tu servidor):

| Lo que pasa | Qué es |
|---|---|
| Responde `{"status":"ok"}` | la red está bien: lo que falta es corregir `servidorLicencias` en esa PC |
| No carga o da tiempo de espera | firewall o `--host`: revisa los dos puntos de arriba |

> Escuchar en toda la red deja los endpoints `/admin/*` al alcance de la oficina, y por eso
> existe la `ADMIN_API_KEY`. Para exponer el servidor a **internet** hace falta además TLS:
> ponlo detrás de un proxy inverso con HTTPS y usa `https://` en los clientes.

### D. Revocar un equipo (trabajador que se va, PC que se retira)

```bash
# Lista los equipos para encontrar el id
curl http://localhost:8000/admin/machines -H "X-Admin-Key: TU_ADMIN_API_KEY"

# Da de baja el equipo 5
curl -X POST "http://localhost:8000/admin/machines/5/revoke?reason=Baja%20de%20personal" \
  -H "X-Admin-Key: TU_ADMIN_API_KEY"
```

El equipo dejará de funcionar cuando su token expire (hasta 30 días para el tier
interno). **No es un apagado instantáneo**: es el precio de permitir trabajo sin
conexión. Si necesitas efecto más rápido, baja `TOKEN_TTL_INTERNAL_DAYS`.

---

## Paso 5 — Armar el instalador para el cliente

```
6-crear-instalador.bat
```

Eso publica la aplicación **autocontenida** y la empaqueta en un solo
**`dist\CadLink-Setup-1.2.0.exe`**. Es lo único que le mandas al cliente: le da
doble clic y ya. No necesita .NET, ni Python, ni la consola, ni permisos de
administrador.

Requiere [Inno Setup 6](https://jrsoftware.org/isdl.php) instalado una vez en tu
máquina (es gratis y sin regalías por instalador). El `.bat` te lo dice si falta.

Al abrirlo **te pregunta qué paquete quieres**: `1` de prueba, para tu propia
computadora, o `2` para el cliente. El de prueba vale aunque la configuración
apunte a `localhost`.

Para el paquete del cliente, el script **se niega a armarlo** si la configuración
todavía apunta a `localhost`, si la dirección del servidor no es `https`, o si
falta la llave pública embebida: los tres casos producen un instalador que no
puede funcionar en casa del cliente.

Si prefieres publicar a mano, el comando sigue siendo:

```powershell
cd client
dotnet publish src\CadLink.App -c Release -r win-x64 --self-contained true
```

### Tu icono

Se toma de la ruta que ya está en la clave `logo` de `cadlink.config.json`, así
que normalmente no hay que hacer nada. Para forzar otro, copia el `.ico` en la
carpeta **`installer`** o junto a los `.bat`. Con eso quedan los tres iconos: el
del ejecutable, el del acceso directo del escritorio y el del propio instalador.

Tiene que ser un `.ico` de verdad, no un `.png` renombrado: el icono va
incrustado en el `.exe` como recurso de Windows y el compilador rechaza otra
cosa. Si tu `logo` apunta a un `.png`, el script te lo dice y usa el de muestra.

El `Assets\app.ico` que viene en el repositorio es un marcador de posición, con
las siete medidas que Windows usa; lo genera `tools/make_icon.py`.

### Antes de distribuirlo

1. **Firma el ejecutable y el instalador** con un certificado de firma de código.
   Sin firma, Windows le muestra al cliente «Windows protegió tu PC» y muchos no
   pasan de ahí. Ya está cableado en el `.bat`: solo faltan las variables
   `CADLINK_FIRMA_PFX` / `CADLINK_FIRMA_NOMBRE`.
2. **Ofusca el ensamblado** si quieres. [ConfuserEx](https://github.com/mkaring/ConfuserEx)
   es gratuito. No hace imposible romperlo, solo lo vuelve más caro que pagar la
   suscripción, que es el objetivo realista.
3. **Prueba en una máquina limpia**, sin .NET y sin tu entorno de desarrollo.

**Todo lo demás de sacarlo al público y cobrarlo por mes está en
[`docs/distribucion.md`](docs/distribucion.md)**: qué hay que endurecer en el
servidor antes de exponerlo a internet, cómo publicarlo con HTTPS, y las dos
formas de cobrar la suscripción (a mano con `/admin/licenses/{clave}/extend`, o
automática conectando la pasarela al webhook que ya existe).

---

## Estructura del proyecto

```
cadlink/
├── docs/
│   ├── arquitectura-licenciamiento.md   Diseño, decisiones y límites del esquema
│   └── distribucion.md                  Sacarlo al público y cobrarlo por mes
│
├── installer/                           Instalador para el cliente final
│   ├── CadLink.iss                      Guion de Inno Setup 6
│   └── LICENCIA.txt                     Contrato de licencia (plantilla)
│
├── server/                              Servidor de licencias (Python + FastAPI)
│   ├── app/
│   │   ├── config.py                    Configuración desde .env
│   │   ├── database.py                  Motor y sesión SQLAlchemy
│   │   ├── models.py                    Machine, License, AuditLog
│   │   ├── tokens.py                    Emisión y firma RS256
│   │   ├── schemas.py                   Validación de entrada/salida
│   │   ├── main.py                      /v1/activate, /v1/renew
│   │   ├── admin.py                     Equipos, licencias, bitácora
│   │   └── webhooks.py                  Pagos: extender, suspender, cancelar
│   ├── scripts/
│   │   ├── generate_keys.py             Par RSA sin OpenSSL (recomendado)
│   │   ├── generate_keys.sh             Par RSA con OpenSSL
│   │   └── register_machine.py          Alta manual de PCs internas
│   ├── requirements.txt
│   └── .env.example
│
├── client/                              Aplicación Windows (.NET 8 + WPF)
│   ├── CadLink.sln
│   └── src/
│       ├── CadLink.Licensing/           Librería de licenciamiento
│       │   ├── MachineFingerprint.cs    Huella de hardware vía WMI
│       │   ├── DomainInfo.cs            SID del dominio de Active Directory
│       │   ├── EmbeddedPublicKey.cs     ⚠️ PON AQUÍ TU LLAVE PÚBLICA
│       │   ├── LicenseTokenVerifier.cs  Verificación RS256, solo RS256
│       │   ├── LicenseCache.cs          Cache cifrado con DPAPI
│       │   ├── LicenseApiClient.cs      Cliente HTTP del servidor
│       │   ├── LicenseService.cs        Política de arranque y gracia offline
│       │   ├── LicenseInfo.cs           Estado para la interfaz
│       │   ├── LicenseTier.cs           Tiers y estados
│       │   └── LicensingOptions.cs      Configuración
│       └── CadLink.App/                 Interfaz de usuario
│           ├── AppInfo.cs               ⚠️ TU MARCA Y URL DEL SERVIDOR
│           ├── App.xaml.cs              Arranque: splash → licencia → ventana
│           ├── SplashWindow.xaml        Pantalla con tu logo
│           ├── ActivationWindow.xaml    Activación interna y externa
│           ├── MainWindow.xaml          Pestañas estilo Excel
│           ├── Models/                  Buses, transformadores, cables, cargas
│           ├── Theme/ExcelTabs.xaml     Estilos de las pestañas
│           └── Assets/logo.png          ⚠️ REEMPLAZA POR TU LOGO
│
└── tools/
    └── make_placeholder_logo.py         Generador del logo temporal
```

---

## Las pestañas

Están **arriba**, debajo de la barra única que lleva el menú y los botones de guardar
en la misma fila:

| Hoja | Qué hace |
|---|---|
| **Proyecto** | Solapa de los planos y juego de planos con su numeración |
| **Secciones Concreto** | La tabla principal. Genera secciones y alzados, con vista previa |
| **Secciones Acero** | Las doce familias del manual IMCA en una tabla, con vista previa del perfil |
| **Zapatas Corridas** | Centrales y de lindero en una sola tabla, con su muro y su cadena |
| **Zapatas Aisladas** | Centrales y de lindero, con su dado y su acomodo |
| **Muros de Contención** | Pendiente de portar |
| **Placa Base** | Placa, anclas, cartabones y soldadura, con vista previa. Dos tipos: **placa base** —se apoya en un dado— y **placa a muro** —en una cadena o una trabe—; el apoyo se toma de *Secciones Concreto* por su ID, y avisa de los libramientos J, K y L al capturar |
| **Conexiones** | Pendiente de portar |
| **ETABS** | Conexión por la CSI OAPI, lectura del modelo y de los piers, y su vista 3D |
| **Dibujar planos estructurales** | La planta por nivel, y el botón *Dibujar en AutoCAD* |
| **Licencia** | Tipo, vigencia, módulos habilitados, huella del equipo, revalidar |

Las columnas calculadas son de solo lectura y se actualizan al instante, igual
que una fórmula de Excel.

### La vista 3D del modelo

La **Vista 3D** del visor del modelo (en *Dibujar planos estructurales*, junto a la planta) usa el
motor gráfico de **STRUCTURAL DESIGN**: three.js dentro de un WebView2, con cámara ortográfica,
luz, aristas, suelo grillado y un cubo de vistas. Abre como el *Set 3D View* de ETABS (planta 225°,
elevación 35°) y cada pieza sale con **su sección real** extruida (rectangular, circular, tubo, I,
C, T, L, cajón), girada como en el modelo y con su punto de inserción (las trabes cuelgan de la
losa). Los muros y las losas llevan su espesor (15 cm y 10 cm si el modelo no lo da).

- **Ratón:** el botón izquierdo gira, el derecho (o el central) mueve y la rueda acerca hacia el
  cursor. Pulsar una pieza enseña su nombre, nivel, sección y largo.
- **Cubo de vistas** (arriba a la derecha): sus caras, aristas y esquinas llevan a esa vista; se
  arrastra para girar; la casita vuelve a la isométrica y encuadra.
- **Los botones de siempre** —*Isométrica, Frente (XZ), Lado (YZ), Planta (XY), Encuadrar*—, las
  casillas de *Mostrar* y la lista del **corte por un eje** (y su lado) mandan sobre la vista.
  Con un corte se mira de frente al eje, desde el lado vacío, y se marca el plano cortado.
- Sigue el tema claro u oscuro de la ventana.

Como la vista nueva ya es extruida, la pestaña **Vista extruida** se esconde. Si el equipo no tiene
el *Microsoft Edge WebView2 Runtime* o WebGL, vuelven las dos vistas de antes (la de alambre y la
extruida, pintadas por CadLink). La página la escribe `CadLink.Memorias/Vista3D` (la escena sale de
`EscenaVista3D`, que se prueba en `tools/prueba-memorias`, sección [30]); three.js va dentro, no
hace falta red. Créditos en [AGRADECIMIENTOS.md](AGRADECIMIENTOS.md).

### La columna circular

La forma se elige en la columna **Elemento**: hay `COLUMNA` y `COLUMNA CIRCULAR`.
Solo la fila puesta como circular se dibuja redonda; las demás no cambian.

> En el plano las dos se rotulan **COLUMNA**. «COLUMNA CIRCULAR» es solo el nombre
> de captura: en el dibujo lo que distingue a una de otra es su forma y su cota de
> diámetro, no el texto del rótulo.

Su armado se captura en tres columnas:

| Columna | Qué hace |
|---|---|
| **N total** | Varillas **totales** del círculo. En una sección redonda no hay lechos |
| **Var total** | Su diámetro. Si va vacía hereda el de *Var esq sup* |
| **Zuncho helic.** | `SI` = el zuncho sube en hélice; vacío = anillos sueltos |

En una fila circular la columna **Base cm** es el **diámetro** y la altura se
ignora; *Revisar datos* lo avisa si traen valores distintos. El estribo diamante
no aplica: es un rombo entre las varillas de dos lechos y en un círculo no hay
lechos.

### Ayudas de captura de la hoja

- **Paneles inmovilizados.** *Elemento* e *ID* se quedan pegados a la izquierda al
  desplazarse por las 27 columnas, y el encabezado no se va al bajar.
- **Color por grupo.** Identificación, geometría, lecho superior, lecho inferior,
  laterales, círculo, estribos, acabado y calculadas llevan cada uno su tono. El
  lecho superior y el inferior son de colores **distintos** a propósito: es el par
  que se confunde al capturar.
- Las columnas **calculadas** van en gris y cursiva, para que se vea que ahí no se
  escribe.

---

## Siguientes pasos sugeridos

1. **Porta UNA macro**, la más valiosa, al importador de Excel con ClosedXML.
   Compara el resultado contra el que produce tu macro actual antes de seguir.
2. **Porta el dibujo de UN tipo de elemento** (las barras) con netDxf.
3. Recién entonces migra el resto. Portar la lógica de dibujo y verificar que
   produzca resultados idénticos es la parte larga del proyecto, no el
   licenciamiento.
4. Conecta el webhook de tu pasarela de pagos a `POST /webhooks/payment` y ajusta
   `_parse_event` al formato de tu proveedor.

## Consideraciones legales

- Tú vendes **tu** software. El cliente debe tener sus propias licencias de
  AutoCAD y de ETAP. Déjalo explícito en tu EULA.
- No redistribuyas DLLs de Autodesk con tu instalador.
- Incluye una exención de responsabilidad sobre los resultados de ingeniería:
  estás en un dominio donde un error de cálculo tiene consecuencias físicas
  reales. Considera un seguro de responsabilidad profesional.

## Librerías recomendadas para lo pendiente

| Necesidad | Librería |
|---|---|
| Leer Excel sin tener Excel instalado | [ClosedXML](https://github.com/ClosedXML/ClosedXML) |
| Escribir DXF sin tener AutoCAD | [netDxf](https://github.com/haplokuon/netDxf) |
| Plugin nativo de AutoCAD | AutoCAD .NET API (`AcCoreMgd.dll`, `AcDbMgd.dll`) |
| ETAP | [etapAPI, su API REST](https://etap.com/product/etap-rest-api) |
| Ofuscación | [ConfuserEx](https://github.com/mkaring/ConfuserEx) |
| Instalador | [Inno Setup](https://jrsoftware.org/isinfo.php) |
