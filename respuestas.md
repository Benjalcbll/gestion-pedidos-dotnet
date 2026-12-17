# Respuestas — Parte 1 (Teórica)

## C# 12 / .NET 8+

### 1. [BASE] Primary Constructors
Son una forma abreviada de declarar parámetros directamente en la definición de una clase o struct. Esos parámetros quedan disponibles en todo el cuerpo de la clase sin tener que escribir campos privados ni un constructor tradicional.

Ejemplo:
```csharp
public class PedidoService(IPedidoRepository repo, ILogger<PedidoService> logger)
{
    public async Task EjecutarAsync() => logger.LogInformation("Usando {Repo}", repo);
}
```

Evitaría usarlos cuando necesito que una dependencia sea estrictamente de solo lectura (`readonly`). Los parámetros de un primary constructor son mutables dentro de la clase, así que si quieres evitar que alguien los reasigne por error en algún método, conviene seguir usando campos `private readonly`.

### 2. [BASE] `record` vs `class` y uso de `record struct`
La diferencia principal está en cómo se comparan y en su intención de uso. Una clase normal se compara por su referencia en memoria (dos objetos distintos nunca son iguales aunque tengan los mismos datos). Un `record` está pensado para ser inmutable y se compara por valor: si dos instancias tienen los mismos valores en sus propiedades, C# las considera iguales.

Usaría un `record struct` para representar valores pequeños e inmutables que se crean y destruyen rápido, como un rango de fechas, coordenadas o un monto con moneda. Al vivir en el stack y no en el heap, evitas generar basura para el Garbage Collector.

### 3. [INTERMEDIO] Collection Expressions
Antes cada tipo de colección tenía su propia forma de inicializarse (`new int[] { 1, 2 }`, `new List<int> { 1, 2 }`, `Array.Empty<int>()`). Las collection expressions unifican todo bajo corchetes (`[1, 2, 3]`) y permiten unir colecciones usando el operador spread (`[..listaA, ..listaB]`). Además, el compilador elige la forma más eficiente de reservar memoria según el tipo de destino, evitando asignaciones innecesarias en el heap cuando trabajas con `Span<T>` o colecciones vacías.

### 4. [INTERMEDIO] `IEnumerable<T>`, `IQueryable<T>` e `IAsyncEnumerable<T>`
`IEnumerable<T>` trabaja en memoria, iterando datos que ya están cargados en tu aplicación. `IQueryable<T>` guarda una estructura de expresiones que un proveedor (como Entity Framework) traduce a SQL para que el filtro o el ordenamiento ocurran directamente en la base de datos. Por su parte, `IAsyncEnumerable<T>` sirve para recibir datos por partes de forma asíncrona (streaming) sin bloquear hilos ni esperar a que toda la lista esté lista en memoria.

Un error clásico de rendimiento ocurre cuando alguien llama a `.ToList()` sobre un `DbSet` (pasándolo a `IEnumerable`) antes de hacer un `.Where(...)`. Si la tabla tiene millones de filas, Entity Framework se trae toda la tabla por la red hacia la RAM del servidor web para recién ahí filtrarla en C#.

### 5. [AVANZADO] Native AOT en .NET 8
Native AOT compila la aplicación directamente a código máquina nativo al momento de publicarla. Esto elimina el compilador JIT en tiempo de ejecución, haciendo que la aplicación arranque en milisegundos y consuma mucha menos memoria.

Impone dos limitaciones fuertes:
1. No puedes usar reflexión dinámica en tiempo de ejecución (como `Reflection.Emit` o cargar ensamblados dinámicamente), porque todo el código debe conocerse al compilar.
2. La serialización JSON tradicional basada en reflexión deja de funcionar. Estás obligado a usar Source Generators (`JsonSerializerContext`) para que `System.Text.Json` genere el código de serialización antes de compilar.

### 6. [AVANZADO] Code Reading
El fragmento tiene tres problemas serios:
1. Usa `async void`: esto impide que quien llama al método pueda esperarlo con `await`, y si ocurre una excepción dentro, puede botar todo el proceso de la aplicación sin que un `try/catch` externo la atrape.
2. Bloquea el hilo con `.Result`: llamar a `.Result` sobre una tarea asíncrona detiene el hilo actual, lo que fácilmente provoca deadlocks y agota el ThreadPool bajo carga.
3. Modifica la lista mientras la recorre: ejecutar `pedidos.Remove(p)` dentro de un `foreach` sobre la misma lista `pedidos` lanza una `InvalidOperationException` apenas elimina el primer elemento.

Así lo corregiría:

```csharp
public async Task ProcesarPedidosAsync(List<Pedido> pedidos, CancellationToken ct = default)
{
    var pendientes = pedidos.Where(p => p.Estado == "Pendiente").ToList();

    foreach (var p in pendientes)
    {
        var resultado = await ProcesarAsync(p, ct);
        pedidos.Remove(p);
    }
}
```

---

## Oracle 12c / SQL

### 7. [BASE] `VARCHAR2` vs `NVARCHAR2`
`VARCHAR2` guarda texto usando el juego de caracteres por defecto con el que se creó la base de datos. `NVARCHAR2` guarda texto siempre en formato Unicode (UTF-16), sin importar cómo esté configurada la base.

Hoy en día casi todas las bases Oracle se crean con juego de caracteres UTF-8 (`AL32UTF8`), así que `VARCHAR2` basta para todo. Usarías `NVARCHAR2` cuando te toca trabajar con una base de datos antigua configurada en un charset limitado (como `WE8ISO8859P1`) y necesitas guardar caracteres especiales, emojis o idiomas como chino o árabe sin que se corrompan.

### 8. [BASE] Paginación en Oracle 12c
Desde Oracle 12c se puede usar el estándar ANSI con `OFFSET` y `FETCH`:

```sql
SELECT id, cliente, total
FROM pedidos
ORDER BY fecha_creacion DESC
OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY;
```

La forma clásica (que aún se ve mucho en sistemas legados) usa `ROWNUM` con subconsultas anidadas:

```sql
SELECT * FROM (
    SELECT a.*, ROWNUM rnum FROM (
        SELECT id, cliente, total FROM pedidos ORDER BY fecha_creacion DESC
    ) a WHERE ROWNUM <= 30
) WHERE rnum > 20;
```

### 9. [INTERMEDIO] Bind Variables
Una bind variable es un parámetro en la consulta SQL (por ejemplo, `:clienteId`) cuyo valor se envía aparte del texto de la consulta.

Es indispensable usarlas por dos motivos. Primero, por rendimiento: Oracle guarda los planes de ejecución en memoria (Shared Pool); si usas bind variables, Oracle reutiliza el mismo plan miles de veces, mientras que si concatenas valores, cada consulta parece distinta y obliga al motor a recompilarla (Hard Parse), disparando el uso de CPU. Segundo, por seguridad, ya que evita cualquier ataque de inyección SQL.

### 10. [INTERMEDIO] `PACKAGE`, `PROCEDURE` y `FUNCTION` en PL/SQL
Una `FUNCTION` siempre devuelve un valor y se puede llamar dentro de una consulta `SELECT`. Un `PROCEDURE` ejecuta una serie de pasos o cambios en datos y no devuelve un valor directamente (aunque puede usar parámetros de salida `OUT`). Un `PACKAGE` es una agrupación lógica que reúne procedimientos, funciones y tipos relacionados, separando su declaración pública (`SPECIFICATION`) de su código interno (`BODY`).

Sobre dónde poner la lógica: por regla general la dejo en .NET porque es mucho más fácil de versionar, probar con tests unitarios y escalar horizontalmente. Solo llevo lógica a PL/SQL cuando hay que procesar lotes masivos de millones de registros y traer esos datos por la red hacia la aplicación sería demasiado lento.

### 11. [AVANZADO] Diagnóstico de un `FULL TABLE SCAN` en 10 millones de filas
Primero sacaría el plan de ejecución real usando `DBMS_XPLAN.DISPLAY_CURSOR` (con la pista `GATHER_PLAN_STATISTICS`) para ver cuántas filas estima Oracle versus cuántas lee realmente, y revisaría los tiempos de espera en AWR o ASH.

Con eso en mano, revisaría tres cosas en orden:
1. Si las columnas del `WHERE` tienen índices, o si la consulta está aplicando una función sobre la columna indexada (como `TRUNC(fecha_creacion) = ...`), lo que invalida el índice.
2. Si las estadísticas de la tabla están desactualizadas (`DBMS_STATS`), haciendo que el optimizador tome malas decisiones.
3. Qué porcentaje de la tabla devuelve la consulta. Si el filtro trae más del 15% o 20% de los 10 millones de filas, leer la tabla completa de forma secuencial es más rápido que saltar de un índice a la tabla millones de veces. Si se consulta por rangos de fecha, evaluaría particionar la tabla.

---

## Arquitectura de Aplicaciones y APIs

### 12. [BASE] Monolito Modular vs Microservicios
Un monolito modular es una sola aplicación desplegable, pero dividida internamente en módulos bien separados donde cada uno es dueño de su lógica y sus datos. Su gran ventaja es la simplicidad operativa: tienes transacciones locales reales, cero latencia de red entre módulos y un solo despliegue. Su desventaja es que si un módulo necesita más recursos, tienes que escalar toda la aplicación completa.

Los microservicios separan cada módulo en un proceso independiente con su propia base de datos. Te permiten escalar y desplegar cada parte por separado, pero a cambio introduces mucha complejidad: problemas de red, consistencia eventual y un esfuerzo grande en monitoreo y despliegue.

### 13. [INTERMEDIO] Separación de responsabilidades en un Monolito Modular (.NET)
En .NET separaría cada módulo en sus propios proyectos (por ejemplo, `Pedidos.Domain`, `Pedidos.Infrastructure`) dejando los repositorios y entidades de acceso a datos con modificador `internal`. Si otro módulo necesita datos de Pedidos, solo puede pedirlos a través de una interfaz pública o contrato (`IPedidosModuleApi`) o mediante eventos en memoria. Para que nadie rompa esa regla por apuro, agregaría pruebas de arquitectura con `NetArchTest` que fallen el build si un módulo referencia la capa de datos de otro.

### 14. [INTERMEDIO] Estrategia de versionado para una API REST
Prefiero el versionado por URL (`/api/v1/pedidos`) usando la librería `Asp.Versioning.Mvc`.

Comparado con el versionado por header (`api-version: 1.0`), el versionado por URL es mucho más directo: cualquiera puede probar un endpoint pegando la ruta en el navegador, los proxies y CDNs lo cachean sin configuraciones raras y en los logs se ve al instante qué versión está llamando cada cliente. Aunque el versionado por header mantiene las rutas más limpias según la teoría REST, en la práctica complica las pruebas y el soporte diario.

### 15. [AVANZADO] Consistencia entre microservicios sin transacciones distribuidas
Usaría el patrón Saga (coreografiado por eventos) apoyado en el patrón Outbox.

Cuando se crea un pedido, el servicio de Pedidos guarda el pedido y un registro del evento `PedidoCreado` en una tabla `Outbox` dentro de la misma transacción local. Un proceso en segundo plano lee esa tabla y publica el evento en RabbitMQ. El servicio de Inventario escucha el evento y descuenta el stock. Si hay stock, publica `StockReservado`; si no alcanza, publica `StockRechazado`. Pedidos escucha esa respuesta y, si fue rechazada, ejecuta una acción compensatoria marcando el pedido como `Cancelado`.

### 16. [AVANZADO] Comunicación síncrona vs asíncrona
En la comunicación síncrona (HTTP/gRPC) quien llama se queda esperando la respuesta. Si el servicio de destino está caído o lento, la petición falla o se degrada en cadena. En la asíncrona (RabbitMQ) dejas el mensaje en una cola y sigues trabajando; si el consumidor se cae, los mensajes esperan en la cola hasta que vuelva a levantar.

Con este stack, usaría HTTP síncrono para consultas de lectura donde el usuario necesita ver el dato en pantalla en ese instante (como listar pedidos). Usaría RabbitMQ para todo lo que pueda ocurrir en segundo plano después de guardar una acción, como confirmar el pedido, generar una factura o enviar un correo.

---

## Blazor Server y MVC

### 17. [BASE] Blazor Server vs Blazor WebAssembly
En Blazor Server todo el código C# corre en el servidor. El navegador solo tiene un script liviano que mantiene abierta una conexión SignalR (WebSockets); cada vez que el usuario hace clic, el evento viaja al servidor, se calcula el cambio en el HTML y se envía de vuelta al navegador. En Blazor WebAssembly se descarga el runtime de .NET al navegador y la aplicación corre directo en el equipo del usuario.

En cuanto a latencia, Blazor Server abre muy rápido la primera vez porque casi no descarga archivos, pero cada clic tiene un pequeño retraso de red. Blazor WebAssembly tarda varios segundos en la carga inicial mientras baja las DLLs, pero una vez cargado responde al instante sin depender de la red para la interfaz.

### 18. [INTERMEDIO] El circuito en Blazor Server
El circuito es el espacio en la memoria del servidor donde Blazor guarda todo el estado de la sesión de un usuario conectado: los valores de sus variables, los componentes abiertos y sus servicios `Scoped`.

Si se corta la conexión de SignalR, la pantalla se bloquea y muestra un aviso intentando reconectar. Si el internet del usuario vuelve antes de que expire el tiempo de espera (3 minutos por defecto), el circuito sigue vivo en el servidor y la pantalla se recupera exactamente donde estaba. Si pasa ese tiempo o el servidor se reinicia, el circuito se destruye y el usuario tiene que recargar la página perdiendo lo que no había guardado.

### 19. [INTERMEDIO] Flujo de una request en ASP.NET Core MVC
Cuando entra una petición HTTP, primero pasa por el middleware de **Routing**, que lee la URL y el verbo HTTP para decidir qué controlador y qué método deben atenderla. Antes de entrar al método, se ejecutan los **filtros** de autorización y de recursos. Luego ocurre el **Model Binding**, donde ASP.NET toma los datos de la ruta, query string o cuerpo JSON, los convierte a los parámetros C# de la acción y ejecuta las validaciones llenando el `ModelState`. Después corren los filtros de acción, se ejecuta el código del controlador y este devuelve un resultado (como `View(modelo)`). Finalmente, el motor Razor toma ese modelo, genera el HTML de la vista `.cshtml` y lo envía de vuelta al navegador.

### 20. [AVANZADO] Operaciones bloqueantes en Blazor Server
Blazor Server ejecuta el código de cada circuito bajo un contexto de sincronización para evitar que dos hilos modifiquen la interfaz al mismo tiempo. Si dentro de un componente llamas a `.Result`, `.Wait()` o haces una consulta pesada de forma síncrona, bloqueas el hilo que atiende ese circuito y le quitas hilos al ThreadPool general del servidor, afectando a otros usuarios conectados.

Para evitarlo, todas las llamadas a base de datos o APIs deben ser `async/await` reales. Si necesitas hacer un cálculo pesado de CPU en memoria, debes envolverlo en `await Task.Run(...)` para liberarlo del contexto del circuito, y si actualizas variables de pantalla desde otro hilo, hacerlo mediante `await InvokeAsync(StateHasChanged)`.

---

## Redis

### 21. [BASE] Casos de uso de Redis en este stack
Más allá de usarlo como caché tradicional para guardar respuestas de consultas repetitivas (como el listado de pedidos o el catálogo de productos), en este stack lo usaría para:
1. **Locks distribuidos:** Si tienes tres instancias de la API corriendo detrás de un balanceador y llega una petición para cerrar la caja del día o descontar un cupo único, un lock en Redis asegura que solo una instancia ejecute ese bloque a la vez.
2. **Rate Limiting:** Contar cuántas peticiones por minuto hace una IP o un usuario usando contadores atómicos con expiración (`INCR` + `EXPIRE`) para frenar abusos antes de que lleguen a Oracle.

### 22. [INTERMEDIO] Estrategias de caché y elección para un catálogo
Las más comunes son **Cache-Aside** (la app busca en Redis; si no está, va a la BD, lo guarda en Redis y responde), **Write-Through** (cada vez que escribes en la BD, actualizas Redis en el mismo paso) y **TTL** (asignar un tiempo de vida para que el dato se borre solo).

Para un catálogo de productos que cambia poco, usaría **Cache-Aside con un TTL largo** (por ejemplo, 1 o 2 horas) combinado con **invalidación explícita**. Es decir, las lecturas van directo a Redis a máxima velocidad, y cuando alguien modifica el precio o stock de un producto en el panel administrativo, ese proceso borra la clave específica de ese producto en Redis.

### 23. [AVANZADO] Evitar el problema de Cache Stampede
El cache stampede pasa cuando expira una clave muy consultada (como la portada de ofertas) y en ese mismo segundo llegan 500 usuarios; todos ven que el dato no está en Redis y los 500 golpean a Oracle al mismo tiempo.

Se evita haciendo que solo una petición reconstruya el dato mientras las demás esperan (patrón Single-Flight, usando un `SemaphoreSlim` local o un lock en Redis, o directamente `HybridCache` en .NET). Como complemento, se agrega un tiempo aleatorio (jitter) al TTL de las claves para evitar que cientos de registros expiren en el mismo segundo exacto.

---

## RabbitMQ

### 24. [BASE] Exchanges: `direct`, `topic` y `fanout`
* **`direct`:** Entrega el mensaje únicamente a las colas cuya clave de enlace (binding key) sea exactamente igual a la routing key con la que se publicó el mensaje.
* **`topic`:** Permite enrutar usando comodines (`*` reemplaza una palabra y `#` reemplaza cero o más palabras). Es útil cuando un consumidor quiere escuchar grupos de eventos, como `pedidos.creado.*` o `pedidos.#`.
* **`fanout`:** Ignora cualquier routing key y manda una copia del mensaje a todas las colas que estén conectadas a ese exchange.

### 25. [INTERMEDIO] Evitar la pérdida de mensajes si falla el consumidor
Primero hay que asegurar que tanto la cola (`durable: true`) como los mensajes (`persistent = true`) se guarden en disco y no solo en la RAM de RabbitMQ. Segundo, el consumidor debe trabajar con confirmación manual (`autoAck: false`). Solo envía el `BasicAck` después de haber guardado los cambios en Oracle. Si el consumidor se cae a mitad de camino, RabbitMQ detecta que se cerró el canal sin confirmación y vuelve a entregar el mensaje a otro consumidor. Si el mensaje falla por un error de datos o agota sus reintentos, se rechaza con `BasicNack(requeue: false)` para moverlo a una **Dead-Letter Queue (DLQ)**, donde queda guardado para revisarlo sin atascar la cola principal.

### 26. [AVANZADO] Diseño de un consumidor idempotente
Para que procesar dos veces el mismo mensaje no duplique efectos, el publicador debe asignar un identificador único (`MessageId` tipo GUID) a cada evento. En el consumidor, se crea una tabla `MensajesProcesados` en Oracle donde el `MessageId` es clave primaria. Dentro de la misma transacción de base de datos donde el consumidor actualiza el pedido o descuenta el saldo, inserta ese `MessageId`. Si el mensaje llega repetido, el `INSERT` falla por clave duplicada; el consumidor captura ese error específico, deshace la transacción sin aplicar cambios y responde `BasicAck` a RabbitMQ para limpiar el mensaje duplicado.

---

## Git / GitHub

### 27. [BASE] Estrategia de branching
Suelo trabajar con **GitHub Flow**. La rama `main` siempre tiene código estable y listo para desplegar. Para cada tarea o corrección se crea una rama corta desde `main` (por ejemplo, `feature/paginacion-pedidos`), se sube el código, se abre un Pull Request para correr los tests automáticos y revisar el código en equipo, y una vez aprobado se fusiona a `main`. Funciona muy bien cuando haces entregas continuas y no necesitas mantener varias versiones viejas del software en paralelo.

### 28. [INTERMEDIO] Qué revisar en un Pull Request antes de aprobarlo
Primero reviso que cumpla con lo que pide la tarea y que contemple casos borde, como listas vacías o valores nulos. Segundo, miro la calidad y seguridad: que no haya credenciales escritas en el código, consultas dentro de bucles (N+1) o llamadas bloqueantes como `.Result`. Tercero, verifico que respete la arquitectura del proyecto (que nadie haya acoplado lógica de negocio directo a la base de datos) y que existan pruebas unitarias cubriendo los cambios nuevos.

### 29. [AVANZADO] Conflictos de merge en `.csproj` o migraciones de EF Core
Si el conflicto es en un `.csproj`, lo abro directamente en un editor de texto y reviso las etiquetas `<PackageReference>` o `<ProjectReference>`. Por lo general son dos paquetes distintos agregados en paralelo; basta con dejar ambos, borrar los marcadores de conflicto (`<<<<<<<`, `=======`, `>>>>>>>`) y correr `dotnet restore` para confirmar que compila.

Si el conflicto es en una migración de Entity Framework Core (especialmente en el `ModelSnapshot.cs`), nunca intento resolver el snapshot a mano porque es muy fácil dejar el estado interno de EF inconsistente. Lo limpio aceptando la versión de `main`, borro los archivos de mi migración local en conflicto y vuelvo a ejecutar `dotnet ef migrations add` para que EF Core genere la migración limpia sobre el modelo actualizado.
