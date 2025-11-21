using LegacyOrderProcessor;
using Moq;
using Xunit;

public class OrderProcessorTests
{
    private readonly Mock<IDatabase> _dbMock;
    private readonly Mock<IEmailService> _emailMock;
    private readonly OrderProcessor _processor;

    public OrderProcessorTests()
    {
        _dbMock = new Mock<IDatabase>();
        _emailMock = new Mock<IEmailService>();
        _processor = new OrderProcessor(_dbMock.Object, _emailMock.Object);
    }

    [Fact]
    public void ProcessOrder_NullOrder_ThrowsArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(() => _processor.ProcessOrder(null));
        Assert.Equal("order", ex.ParamName);
    }

    [Fact]
    public void ProcessOrder_TotalAmountZero_ReturnsFalse()
    {
        var order = new Order { TotalAmount = 0 };
        var result = _processor.ProcessOrder(order);
        Assert.False(result);
    }

    [Fact]
    public void ProcessOrder_TotalAmountNegative_ReturnsFalse()
    {
        var order = new Order { TotalAmount = -50m };
        var result = _processor.ProcessOrder(order);
        Assert.False(result);
    }

    [Fact]
    public void ProcessOrder_DatabaseNotConnected_CallsConnectOnce()
    {
        _dbMock.Setup(x => x.IsConnected).Returns(false);
        var order = new Order { Id = 1, CustomerEmail = "test@test.com", TotalAmount = 150m };

        _processor.ProcessOrder(order);

        _dbMock.Verify(x => x.Connect(), Times.Once);
    }

    [Fact]
    public void ProcessOrder_DatabaseAlreadyConnected_DoesNotCallConnect()
    {
        _dbMock.Setup(x => x.IsConnected).Returns(true);
        var order = new Order { TotalAmount = 150m };

        _processor.ProcessOrder(order);

        _dbMock.Verify(x => x.Connect(), Times.Never);
    }

    [Fact]
    public void ProcessOrder_ValidOrder_CallsSaveExactlyOnce()
    {
        _dbMock.Setup(x => x.IsConnected).Returns(true);
        var order = new Order { Id = 5, TotalAmount = 200m };

        _processor.ProcessOrder(order);

        _dbMock.Verify(x => x.Save(order), Times.Once);
    }

    [Fact]
    public void ProcessOrder_AmountGreaterThan100_SendsEmailConfirmation()
    {
        _dbMock.Setup(x => x.IsConnected).Returns(true);
        var order = new Order { Id = 10, CustomerEmail = "customer@mail.ru", TotalAmount = 150m };

        _processor.ProcessOrder(order);

        _emailMock.Verify(x => x.SendOrderConfirmation("customer@mail.ru", 10), Times.Once);
    }

    [Fact]
    public void ProcessOrder_AmountExactly100_DoesNotSendEmail()
    {
        _dbMock.Setup(x => x.IsConnected).Returns(true);
        var order = new Order { TotalAmount = 100m };

        _processor.ProcessOrder(order);

        _emailMock.Verify(x => x.SendOrderConfirmation(It.IsAny<string>(), It.IsAny<int>()), Times.Never);
    }

    [Fact]
    public void ProcessOrder_SuccessfulProcessing_SetsIsProcessedToTrue()
    {
        _dbMock.Setup(x => x.IsConnected).Returns(true);
        var order = new Order { TotalAmount = 200m, IsProcessed = false };

        _processor.ProcessOrder(order);

        Assert.True(order.IsProcessed);
    }

    [Fact]
    public void ProcessOrder_DatabaseSaveThrowsException_ReturnsFalse_AndDoesNotSendEmail()
    {
        _dbMock.Setup(x => x.IsConnected).Returns(true);
        _dbMock.Setup(x => x.Save(It.IsAny<Order>())).Throws(new Exception("DB error"));

        var order = new Order { Id = 99, CustomerEmail = "test@test.com", TotalAmount = 500m };

        var result = _processor.ProcessOrder(order);

        Assert.False(result);
        Assert.False(order.IsProcessed);
        _emailMock.Verify(x => x.SendOrderConfirmation(It.IsAny<string>(), It.IsAny<int>()), Times.Never);
    }
}