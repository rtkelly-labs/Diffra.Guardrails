import random

from pricing import Basket


def test_the_total_is_the_price_of_one_item():
    # Arrange
    price = random.randint(1, 100)
    basket = Basket(prices=[price])

    # Act
    total = basket.total()

    # Assert
    assert total == price, "one item costs its own price"
