# Sistema de Gestión de Pedidos (.NET 8)

Este repositorio contiene el mini sistema de gestión de pedidos desarrollado en .NET 8 y C# 12. Integra una Web API, interfaz en Blazor Server, base de datos Oracle, caché en Redis y mensajería asíncrona con RabbitMQ.

## Cómo está organizado el código

Armé la solución pensando en un monolito modular. Aunque el dominio es acotado, separé las responsabilidades en proyectos distintos para mantener las reglas de negocio aisladas de la infraestructura:

```text
GestionPedidos.sln
├── docker-compose.yml               # Contenedores de Oracle XE, Redis y RabbitMQ
├── respuestas.md                    # Respuestas a la parte teórica
├── README.md                        # Esta guía
├── src/
│   ├── GestionPedidos.Domain/       # Entidades (Pedido, ItemPedido), enums y contratos de repositorio
│   ├── GestionPedidos.Application/  # Casos de uso, DTOs, validaciones con FluentValidation e interfaces
│   ├── GestionPedidos.Infrastructure/ # Mapeo de Oracle con EF Core, Redis y RabbitMQ
│   └── GestionPedidos.WebApi/       # Controladores REST, vista Blazor Server, Serilog y Health Checks
└── tests/
    └── GestionPedidos.UnitTests/    # Pruebas unitarias con xUnit, Moq y FluentAssertions
```

## Cómo levantar el entorno local

Necesitas tener instalado el SDK de .NET 8 y Docker Desktop (o Docker Engine con Compose).

### 1. Arrancar la infraestructura
Desde la raíz del proyecto, levanta los servicios de base de datos, caché y mensajería:

```bash
docker-compose up -d
```

Ten en cuenta que Oracle 21c XE tarda entre 40 y 60 segundos en iniciar la primera vez mientras crea la base `XEPDB1`. Puedes revisar cuándo está listo mirando los logs:

```bash
docker logs -f pedidos-oracle
```

Cuando veas el mensaje `DATABASE IS READY TO USE!`, ya puedes continuar.

### 2. Ejecutar la aplicación
Inicia el proyecto principal. Este mismo proceso levanta la API, la interfaz web en Blazor y el trabajador en segundo plano que escucha los eventos de RabbitMQ:

```bash
dotnet run --project src/GestionPedidos.WebApi
```

Al arrancar, la aplicación revisa si existen las tablas `PEDIDOS` e `ITEMS_PEDIDO` en Oracle y las crea automáticamente si hace falta.

### 3. Direcciones útiles
* Vista de Blazor Server: `http://localhost:5000/pedidos`
* Swagger de la API: `http://localhost:5000/swagger`
* Estado de los servicios (Health Check): `http://localhost:5000/health`
* Consola de RabbitMQ: `http://localhost:15672` (usuario `guest`, clave `guest`)

### 4. Correr las pruebas
```bash
dotnet test
```

## Decisiones técnicas que tomé

**Un solo proyecto host para la API y Blazor**
Decidí alojar los controladores REST y los componentes de Blazor Server dentro de `GestionPedidos.WebApi`. Esto simplifica mucho levantar y probar el sistema en local con un solo comando, sin perder la separación interna de capas en `Domain`, `Application` e `Infrastructure`.

**Invalidación de caché por versión en Redis**
Cuando se lista de forma paginada, se generan varias claves en Redis (página 1, página 2, distintos tamaños). Borrarlas usando comandos como `KEYS *` bloquea el servidor de caché. Para evitarlo, guardo un contador entero en la clave `pedidos:version`. Cada listado se guarda usando esa versión en su nombre (por ejemplo, `pedidos:v1:p1:s10`). Cuando se crea o confirma un pedido, simplemente incremento ese número en Redis con `INCR`. Las páginas viejas dejan de leerse al instante y expiran solas por TTL.

**Confirmación manual y Dead-Letter Queue en RabbitMQ**
Desactivé el `autoAck` en el consumidor (`OrderCreatedConsumer`). El mensaje solo se confirma (`BasicAck`) después de actualizar el pedido en Oracle e invalidar la caché. Si llega un mensaje malformado o falla el procesamiento, se rechaza con `BasicNack(requeue: false)` para enviarlo directo a una cola de descarte (`pedidos.dlq`) y evitar que trabe la cola principal.

**Convenciones de Oracle y manejo de errores**
En `AppDbContext` mapeé explícitamente las tablas y columnas en mayúsculas con precisión `NUMBER(18,2)`. La paginación usa `Skip` y `Take`, que el proveedor de Oracle traduce a `OFFSET ... ROWS FETCH NEXT ... ROWS ONLY`. Para los errores de validación y excepciones no controladas, agregué un `GlobalExceptionHandler` que devuelve respuestas estándar `ProblemDetails`.

## Qué cambiaría o agregaría con más tiempo

* **Patrón Outbox:** Hoy guardo el pedido en Oracle y luego publico el evento en RabbitMQ por separado. Si RabbitMQ se cae justo en ese milisegundo, el evento se pierde. En producción guardaría el evento en una tabla `OUTBOX` dentro de la misma transacción de Oracle y un proceso aparte se encargaría de publicarlo.
* **Idempotencia en el consumidor:** Guardaría los IDs de los eventos ya procesados en una tabla con clave única en Oracle. Así, si RabbitMQ entrega un mensaje duplicado por un corte de red, el consumidor lo ignora sin volver a procesar el pedido.
* **Reintentos con Polly:** Agregaría políticas de reintento exponencial para tolerar microcortes en las conexiones hacia Oracle, Redis o RabbitMQ.
* **Pruebas de integración:** Sumaría tests levantando contenedores reales con Testcontainers para validar el flujo completo de punta a punta contra Oracle y RabbitMQ.
* **Dockerfile de la aplicación:** Incluiría la imagen de la app .NET dentro del `docker-compose.yml` para levantar todo el stack sin depender del SDK local.
