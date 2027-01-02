---
inclusion: always
---

# Versión de CadLink

- **La versión actual es la 1.2** (`<Version>1.2.0</Version>` en `client/src/CadLink.App/CadLink.App.csproj`). La pidió el usuario el 29 de diciembre de 2026. La 1.1.0 y la 1.0.0 ya quedaron atrás: no las vuelvas a poner.
- Se escribe con tres números (`1.2.0`) en el `.csproj`. Con dos, la app mostraría `1.2.-1`, porque lee `Major.Minor.Build`. Al usuario se le dice "versión 1.2".
- Se escribe también en el `#define Version` de respaldo de `installer/CadLink.iss`, que tiene que coincidir (lo vigila `tools/verificar_instalador.py`). Ese archivo va en ASCII y con CRLF, como los `.bat`.
- De ahí salen el nombre del instalador (`CadLink-Setup-1.2.0-OFICINA.exe`), lo que aparece en *Agregar o quitar programas* y lo que la app le reporta al servidor de licencias.
- **La versión la decide el usuario.** No la subas por tu cuenta; cuando él diga la siguiente, se cambia en el `.csproj` y en el `.iss`.
- `10-actualizar.bat` baja de GitHub la versión más nueva de la rama a una carpeta nueva, junto a la de ahora, sin tocar la de ahora.
