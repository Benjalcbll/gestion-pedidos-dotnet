using FluentAssertions;
using FluentValidation;
using GestionPedidos.Application.DTOs;
using GestionPedidos.Application.Interfaces;
using GestionPedidos.Application.Services;
using GestionPedidos.Application.Validators;
using GestionPedidos.Domain.Entities;
using GestionPedidos.Domain.Enums;
using GestionPedidos.Domain.Events;
using GestionPedidos.Domain.Repositories;
using Microsoft.Extensions.Logging;
using Moq;

namespace GestionPedidos.UnitTests;

public class PedidoServiceTests
{
    private readonly Mock<IPedidoRepository> _repositoryMock;
    private readonly Mock<ICacheService> _cacheServiceMock;
    private readonly Mock<IEventPublisher> _eventPublisherMock;
    private readonly IValidator<CrearPedidoRequest> _validator;
    private readonly Mock<ILogger<PedidoService>> _loggerMock;
    private readonly PedidoService _sut;

    public PedidoServiceTests()
    {
        _repositoryMock = new Mock<IPedidoRepository>();
        _cacheServiceMock = new Mock<ICacheService>();
        _eventPublisherMock = new Mock<IEventPublisher>();
        _validator = new CrearPedidoValidator();
        _loggerMock = new Mock<ILogger<PedidoService>>();

        _sut = new PedidoService(
            _repositoryMock.Object,
            _cacheServiceMock.Object,
            _eventPublisherMock.Object,
            _validator,
            _loggerMock.Object);
    }

    [Fact]
    public async Task CrearPedidoAsync_ConDatosValidos_DebePersistirInvalidarCacheYPublicarEvento()
    {
        // Arrange
        var request = new CrearPedidoRequest(
            Cliente: "Distribuidora Sur SpA",
            Items:
            [
                new ItemPedidoRequest("Teclado Mecánico", 2, 45000m),
                new ItemPedidoRequest("Mouse Inalámbrico", 1, 20000m)
            ]);

        // Act
        var resultado = await _sut.CrearPedidoAsync(request);

        // Assert
        resultado.Should().NotBeNull();
        resultado.Id.Should().NotBeEmpty();
        resultado.Cliente.Should().Be("Distribuidora Sur SpA");
        resultado.Estado.Should().Be(EstadoPedido.Pendiente.ToString());
        resultado.Total.Should().Be(110000m);
        resultado.Items.Should().HaveCount(2);

        _repositoryMock.Verify(
            r => r.AddAsync(It.Is<Pedido>(p => p.Cliente == "Distribuidora Sur SpA" && p.Total == 110000m), It.IsAny<CancellationToken>()),
            Times.Once);

        _repositoryMock.Verify(
            r => r.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Once);

        _cacheServiceMock.Verify(
            c => c.IncrementVersionAsync("pedidos:version", It.IsAny<CancellationToken>()),
            Times.Once);

        _eventPublisherMock.Verify(
            e => e.PublishAsync(
                It.Is<OrderCreatedEvent>(ev => ev.PedidoId == resultado.Id && ev.Total == 110000m),
                "pedido.creado",
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task CrearPedidoAsync_SinItems_DebeLanzarValidationExceptionYNoPersistir()
    {
        // Arrange
        var request = new CrearPedidoRequest(
            Cliente: "Cliente Válido",
            Items: []);

        // Act
        Func<Task> act = async () => await _sut.CrearPedidoAsync(request);

        // Assert
        await act.Should().ThrowAsync<ValidationException>()
            .WithMessage("*al menos un ítem*");

        _repositoryMock.Verify(r => r.AddAsync(It.IsAny<Pedido>(), It.IsAny<CancellationToken>()), Times.Never);
        _eventPublisherMock.Verify(e => e.PublishAsync(It.IsAny<OrderCreatedEvent>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CrearPedidoAsync_ConClienteVacio_DebeLanzarValidationException(string clienteInvalido)
    {
        // Arrange
        var request = new CrearPedidoRequest(
            Cliente: clienteInvalido,
            Items: [new ItemPedidoRequest("Monitor 27", 1, 150000m)]);

        // Act
        Func<Task> act = async () => await _sut.CrearPedidoAsync(request);

        // Assert
        await act.Should().ThrowAsync<ValidationException>()
            .WithMessage("*cliente es obligatorio*");

        _repositoryMock.Verify(r => r.AddAsync(It.IsAny<Pedido>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ObtenerPedidosAsync_CuandoExisteEnCache_DebeRetornarDesdeRedisSinConsultarRepositorio()
    {
        // Arrange
        const int page = 1;
        const int pageSize = 10;
        const long version = 3;
        var expectedKey = $"pedidos:v{version}:p{page}:s{pageSize}";

        var cachedResponse = new PagedResult<PedidoResponse>(
            Items:
            [
                new PedidoResponse(
                    Guid.NewGuid(),
                    "Cliente Cacheado",
                    DateTime.UtcNow,
                    "Confirmado",
                    50000m,
                    [])
            ],
            TotalCount: 1,
            Page: page,
            PageSize: pageSize);

        _cacheServiceMock
            .Setup(c => c.GetVersionAsync("pedidos:version", It.IsAny<CancellationToken>()))
            .ReturnsAsync(version);

        _cacheServiceMock
            .Setup(c => c.GetAsync<PagedResult<PedidoResponse>>(expectedKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(cachedResponse);

        // Act
        var resultado = await _sut.ObtenerPedidosAsync(page, pageSize);

        // Assert
        resultado.Should().BeEquivalentTo(cachedResponse);
        _repositoryMock.Verify(
            r => r.GetPagedAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ObtenerPedidosAsync_CuandoNoExisteEnCache_DebeConsultarRepositorioYGuardarEnRedis()
    {
        // Arrange
        const int page = 1;
        const int pageSize = 5;
        const long version = 1;
        var expectedKey = $"pedidos:v{version}:p{page}:s{pageSize}";

        var pedidoDominio = new Pedido("Cliente Oracle", [new ItemPedido("SSD 1TB", 1, 75000m)]);

        _cacheServiceMock
            .Setup(c => c.GetVersionAsync("pedidos:version", It.IsAny<CancellationToken>()))
            .ReturnsAsync(version);

        _cacheServiceMock
            .Setup(c => c.GetAsync<PagedResult<PedidoResponse>>(expectedKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync((PagedResult<PedidoResponse>?)null);

        _repositoryMock
            .Setup(r => r.GetPagedAsync(page, pageSize, It.IsAny<CancellationToken>()))
            .ReturnsAsync(([pedidoDominio], 1));

        // Act
        var resultado = await _sut.ObtenerPedidosAsync(page, pageSize);

        // Assert
        resultado.TotalCount.Should().Be(1);
        resultado.Items.Should().HaveCount(1);
        resultado.Items[0].Cliente.Should().Be("Cliente Oracle");

        _cacheServiceMock.Verify(
            c => c.SetAsync(expectedKey, It.IsAny<PagedResult<PedidoResponse>>(), TimeSpan.FromMinutes(5), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ConfirmarPedidoAsync_CuandoPedidoExiste_DebeCambiarEstadoAConfirmadoEInvalidarCache()
    {
        // Arrange
        var pedido = new Pedido("Cliente Pendiente", [new ItemPedido("Cable HDMI", 3, 5000m)]);
        pedido.Estado.Should().Be(EstadoPedido.Pendiente);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(pedido.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(pedido);

        // Act
        await _sut.ConfirmarPedidoAsync(pedido.Id);

        // Assert
        pedido.Estado.Should().Be(EstadoPedido.Confirmado);

        _repositoryMock.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _cacheServiceMock.Verify(c => c.IncrementVersionAsync("pedidos:version", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ConfirmarPedidoAsync_CuandoPedidoNoExiste_NoDebeGuardarNiInvalidarCache()
    {
        // Arrange
        var idInexistente = Guid.NewGuid();
        _repositoryMock
            .Setup(r => r.GetByIdAsync(idInexistente, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Pedido?)null);

        // Act
        await _sut.ConfirmarPedidoAsync(idInexistente);

        // Assert
        _repositoryMock.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _cacheServiceMock.Verify(c => c.IncrementVersionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
