from datetime import datetime

from pricing import Basket


def test_a_receipt_carries_its_date():
    # Arrange
    basket = Basket(prices=[40, 60])

    # Act
    receipt = basket.checkout()

    # Assert
    assert receipt.date == datetime.now().date(), "a receipt is dated the day it is issued"
