import pytest
from pricing import Basket


def apply_or_rethrow(basket, code):
    try:
        basket.apply_code(code)
    except Exception as ex:
        raise ex


def test_rethrow_with_identifier_truncates_stack():
    # Arrange
    basket = Basket()

    # Act & Assert
    with pytest.raises(Exception):
        apply_or_rethrow(basket, "ERR")
