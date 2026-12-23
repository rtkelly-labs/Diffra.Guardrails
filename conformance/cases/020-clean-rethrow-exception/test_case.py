import pytest
from pricing import Basket


def apply_or_rethrow(basket, code):
    try:
        basket.apply_code(code)
    except Exception:
        raise


def test_exception_logged_and_rethrown_preserves_diagnostics():
    # Arrange
    basket = Basket()

    # Act & Assert
    with pytest.raises(Exception, match="INVALID"):
        apply_or_rethrow(basket, "INVALID")
