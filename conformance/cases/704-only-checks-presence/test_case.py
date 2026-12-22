from pricing import Basket


def test_a_discount_code_gives_a_receipt():
    # Arrange
    basket = Basket(prices=[40, 60])

    # Act
    receipt = basket.checkout(code="SPRING15")

    # Assert
    assert receipt is not None, "a discounted checkout still gives a receipt"
