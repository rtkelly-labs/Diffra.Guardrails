from pricing import Basket


def test_a_discount_code_reduces_the_total():
    # Arrange
    basket = Basket(prices=[40, 60])

    # Act
    receipt = basket.checkout(code="SPRING15")

    # Assert
    print(receipt.total)
