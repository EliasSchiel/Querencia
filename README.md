# Querencia · *Amar es adoptar*

![Querencia](wwwroot/img/og-querencia.jpg)

Plataforma web de **adopción responsable de mascotas** para toda la Argentina, con lugar propio para las
asociaciones protectoras: adopciones, primeros hogares, tránsitos y pedidos de ayuda con rendición de cuentas.

- **Sitio publicado:** https://proyecto-querencia.runasp.net
- **Pruebas end-to-end (Java + Selenium + Cucumber):** https://github.com/EliasSchiel/Querencia-e2e · [reporte diario](https://eliasschiel.github.io/Querencia-e2e/)

Trabajo Final Integrador de **Programación Web** (ASP.NET Core MVC). La identidad visual (nombre, isotipo, colores y
tipografías) se desarrolló en paralelo para la materia **Identidad Visual**.

---

## Requisitos de la consigna y dónde se cumplen

| Requisito | Implementación |
| --- | --- |
| ASP.NET Core MVC | Controladores en `Controllers/`, vistas Razor en `Views/`, ViewModels en `ViewModels/` |
| SQL Server + EF Core | Code First con 4 migraciones (`Migrations/`), `Data/ApplicationDbContext.cs` |
| Al menos 7 tablas | **18 tablas propias** + 7 de Identity (ver [Modelo de datos](#modelo-de-datos)) |
| Identity con al menos 2 roles | 3 roles: **Administrador**, **Usuario** y **Asociacion** (`Models/Roles.cs`, creados en `Data/DbSeeder.cs`) |
| CRUD con validaciones | Mascotas, publicaciones, solicitudes, catálogos, asociaciones. DataAnnotations + `IValidatableObject` + validador propio de CUIT (`Helpers/Validaciones.cs`), en cliente y servidor |
| Carga de archivos | Fotos de mascotas, perfil, logos y seguimientos; PDF de documentación, actas y comprobantes (`Services/ArchivoService.cs`) |
| Modales, AJAX y SweetAlert2 | Catálogos en modales con vistas parciales, acciones por AJAX con token antiforgery, confirmaciones y avisos (`wwwroot/js/site.js`) |
| Bootstrap 5 | Maquetación responsive con estilos propios de la marca (`wwwroot/css/site.css`) |
| Auditoría | Columnas de quién y cuándo en cada entidad + historial de cambios «antes → después» (override de `SaveChangesAsync`) |
| Módulo de IA | Chat asistente y redacción de descripciones con Google Gemini (`Services/GeminiService.cs`, `Controllers/AsistenteController.cs`) |

## Qué hace

- **Visitantes:** ven las publicaciones y las filtran por tipo, provincia, localidad, especie, tamaño y sexo; conocen a las asociaciones, donan, leen las *Historias felices*, consultan al asistente y escriben por el formulario de contacto (auspicios, localidades que faltan, sugerencias).
- **Usuarios:** cargan sus mascotas con fotos, las publican (pasan por revisión), reciben solicitudes, eligen a la familia, registran la entrega con acta en PDF y comparten un seguimiento; quien adopta puede publicar cada novedad en *Historias felices* y el menú le avisa cuando corresponde contar cómo sigue (y a quien la dio, cuando hay novedades nuevas). También se postulan para adoptar o ser tránsito, guardan favoritas y denuncian publicaciones sospechosas.
- **Asociaciones:** se registran con CUIT y documentación; un administrador las verifica. Verificadas, publican sin revisión previa y usan cuatro tipos de publicación: adopción, primer hogar, busca tránsito y pedido de ayuda. Cargan sus propios datos para recibir donaciones.
- **Administrador:** modera publicaciones, verifica asociaciones, corrobora los comprobantes de las colectas, revisa denuncias, gestiona catálogos y auspiciantes, atiende los mensajes de contacto (y agrega con un clic las localidades que se piden), asigna administradores, bloquea usuarios y consulta la auditoría y el registro de errores.

### Flujo de adopción

```
Pendiente ──aprobar──> Publicada ──elegir solicitud──> EnProceso ──registrar entrega──> Adoptada / EnTransito
    │  ↑                   │
 rechazar │ corregir        ├──retirar (dueño, admin o baja de cuenta)──> Retirada
    ↓  │                   └──(pedido de ayuda) cerrar──> Finalizada ──comprobante──> En revisión → Aprobado / Rechazado
 Rechazada
```

1. Quien cuida a la mascota la publica. Si es un particular queda **En revisión**; si es una asociación verificada, **Publicada**.
2. Los interesados envían una **solicitud** con un cuestionario corto.
3. Quien publica elige una → **En proceso**; las demás quedan *No seleccionadas* y ambas partes ven el contacto del otro.
4. Se registra la entrega → **Adoptada** (o **En tránsito**). El adoptante cuenta novedades en el seguimiento (a los 7 días y después cada 30, el menú se lo recuerda) y puede compartirlas en **Historias felices**.

### Reglas de negocio

- **Sin venta de animales ni comisiones.** Las donaciones van directo a la cuenta de cada asociación; Querencia solo muestra sus datos.
- **Colectas con rendición:** al cerrar un pedido de ayuda que recaudó dinero, la asociación sube el comprobante de lo que pagó (por ejemplo, la factura del veterinario). Un administrador lo corrobora y la ficha muestra «Rendición verificada». **Una asociación puede tener como máximo 3 colectas sin comprobante aprobado** (`Publicacion.ColectaSinRendir`, validado en `PublicacionesController.Crear`).
- **Denuncias:** una por persona y publicación; el administrador puede retirar la publicación con un motivo visible para quien publicó.
- **Historias felices:** solo con consentimiento explícito por novedad; se publica el primer nombre, nunca apellido ni contacto. El administrador puede quitar una historia.
- **Auspiciantes:** banda de 4 lugares en el inicio y en el listado, rotulada como publicidad y con enlaces `rel="sponsored"`; los lugares libres invitan a auspiciar.
- **Baja de cuenta:** se anonimizan los datos personales en lugar de borrar la fila, para no romper el historial de adopciones de la otra persona (Ley 25.326).

## Arquitectura

```
Navegador ── Razor + Bootstrap + site.js (AJAX, SweetAlert2, modales)
   │
Controllers ── validan (ViewModels + ModelState), aplican las reglas y responden vista o JSON
   │
Services ── ArchivoService (archivos), GeminiService (IA), UbicacionService (provincias/Georef), CorreoService (SMTP)
   │
ApplicationDbContext (EF Core) ── auditoría automática en SaveChangesAsync
   │
SQL Server
```

### Modelo de datos

**Catálogos:** `Provincias`, `Localidades`, `Especies`, `Razas`.
**Personas y organizaciones:** `AspNetUsers` (extendida con `ApplicationUser`) y `Asociaciones` (1:1 con el usuario).
**Adopción:** `Mascotas`, `FotosMascota`, `Publicaciones`, `SolicitudesAdopcion`, `Adopciones` (1:1 con la solicitud), `Seguimientos`, `Favoritos` (N:M con clave compuesta).
**Moderación y control:** `ComprobantesColecta` (1:1 con el pedido de ayuda), `Denuncias`, `Auditorias`, `RegistrosError`.
**Comunidad:** `Auspiciantes` (con orden y vigencia) y `MensajesContacto` (formulario de contacto; no se audita porque tiene datos personales de quien escribe).

Decisiones: enums guardados como texto, `DeleteBehavior.Restrict` por defecto (cascada solo en fotos, seguimientos y favoritos) e índices únicos en CUIT, denuncias y localidad por provincia.

## Módulo de IA

El modelo no conoce Querencia: en cada consulta, `AsistenteController.ArmarInstruccionesChat` le envía las reglas del
asistente, cómo funciona el sitio y **las publicaciones activas leídas de la base** (primero las de la provincia de la
persona), junto con los últimos mensajes de la conversación. Así solo recomienda mascotas reales y enlaza sus fichas.
La misma integración redacta la descripción de una mascota a partir de los datos del formulario.
La clave nunca está en el código, las consultas tienen límite por persona y solo se envían datos que ya son públicos.

## Seguridad

- Protección CSRF con token antiforgery (también en las llamadas AJAX) y ViewModels contra *overposting*.
- Roles con `[Authorize]`, bloqueo tras 5 intentos fallidos y recuperación de contraseña con token de un solo uso.
- Límite de pedidos (`AddRateLimiter`) para el asistente, el ingreso, el registro, las denuncias y el formulario de contacto (que además tiene un campo trampa contra robots).
- Archivos con nombre GUID, validados por contenido; fotos sin metadatos EXIF (ubicación GPS). Documentación, actas y comprobantes fuera de `wwwroot`, servidos solo a quien corresponde.
- Encabezados de seguridad (`nosniff`, `X-Frame-Options`, `Referrer-Policy`) y HTTPS con HSTS.
- Datos sensibles fuera del repositorio: User Secrets en desarrollo y `appsettings.Production.json` (ignorado por git) en el servidor.

## Calidad y pruebas

La suite **[Querencia-e2e](https://github.com/EliasSchiel/Querencia-e2e)** (Java, Selenium, Cucumber, Allure) prueba el
sitio desde el navegador: 43 escenarios entre navegación, búsqueda, seguridad, versión celular, registro, el flujo de
adopción completo, la regla de colectas y las denuncias. Los escenarios de solo lectura corren todos los días contra
producción con GitHub Actions. Las vistas tienen atributos `data-testid` para que las pruebas no dependan de textos ni estilos.

## Cómo ejecutarlo

Requisitos: .NET 9 SDK, SQL Server LocalDB (incluido en Visual Studio) y, opcionalmente, una clave de Google AI Studio.

1. Abrí `Querencia.sln` en Visual Studio.
2. (Opcional) Configurá la clave de Gemini: clic derecho en el proyecto → **Administrar secretos de usuario**:

   ```json
   { "Gemini": { "ApiKey": "TU_CLAVE" } }
   ```

   Sin clave el sitio funciona igual; el asistente avisa que no está disponible.
3. Ejecutá con **F5**. Al iniciar, la app aplica las migraciones y carga provincias, localidades, catálogos y datos de prueba.

### Usuarios de prueba (solo en desarrollo)

| Rol | Correo | Contraseña |
| --- | --- | --- |
| Administrador | admin@querencia.com | Admin123 |
| Usuario | usuario@querencia.com | Usuario123 |
| Usuario | maria@querencia.com | Maria123 |
| Asociación verificada | refugio@querencia.com | Refugio123 |
| Asociación en verificación | asociacion@querencia.com | Asociacion123 |

Se crean únicamente con `ASPNETCORE_ENVIRONMENT=Development`. En producción no existen.

### Configuración

| Clave | Para qué |
| --- | --- |
| `ConnectionStrings:DefaultConnection` | Base de datos (LocalDB por defecto) |
| `Gemini:ApiKey`, `Gemini:Modelo` | Asistente con IA |
| `Querencia:Admin:Email`, `Password`, `Nombre` | Administrador real; se crea al iniciar si no existe |
| `Querencia:DatosDemo` | Fuerza o desactiva los datos de prueba (por defecto, solo en desarrollo) |
| `Querencia:LimitarPedidos` | Límite de pedidos (apagado en desarrollo para las pruebas E2E) |
| `Querencia:EmailContacto` | Correo de la política de privacidad |
| `Correo:*` | SMTP para «Olvidé mi contraseña» (Gmail con contraseña de aplicación) |
| `AdSense:*`, `Querencia:Donaciones:*` | Anuncios y enlaces para sostener el proyecto |

## Despliegue

Publicado en **MonsterASP.NET** (IIS + SQL Server) con Web Deploy. La configuración de producción vive en
`appsettings.Production.json`, que no se sube al repositorio. Al arrancar, la app aplica las migraciones pendientes y
crea el administrador. Las fotos (`wwwroot/uploads`) y los archivos privados (`App_Data`) no se publican ni se pisan.

## Estructura

| Carpeta | Contenido |
| --- | --- |
| `Controllers/` | Publicaciones, Mascotas, Solicitudes, Adopciones, Historias, Favoritos, Asociaciones, Donar, Auspiciantes, Contacto, Admin, Catalogos, Asistente, Cuenta, Ubicacion, Seo y Home |
| `ViewComponents/` | Banda de auspiciantes (inicio y listado) |
| `Models/` | Entidades; `EntidadAuditable` es la base con quién y cuándo |
| `Data/` | `ApplicationDbContext` (relaciones y auditoría) y `DbSeeder` (datos iniciales) |
| `Services/` | Archivos, correo, Gemini, ubicación, avisos del seguimiento y mensajes de Identity en español |
| `ViewModels/` | Modelos de cada formulario con sus validaciones |
| `Helpers/` | Extensiones para vistas, validador de CUIT y hora de Argentina |
| `wwwroot/` | Estilos de la marca, scripts e imágenes |

---

Desarrollado por **Elias Schiel** · Santa Rosa, La Pampa · 2026
