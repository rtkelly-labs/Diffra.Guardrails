import time

from pricing import Basket


def test_an_abandoned_basket_expires():
    # Arrange
    basket = Basket(prices=[40, 60], expires_after=0.1)
    time.sleep(0.2)

    # Act
    expired = basket.is_expired()

    # Assert
    assert expired, "a basket left past its limit is given up"
