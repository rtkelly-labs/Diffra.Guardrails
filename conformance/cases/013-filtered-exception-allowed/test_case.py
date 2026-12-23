from pricing import Basket


def rejects_as_expired(basket, code):
    try:
        basket.apply_code(code)
        return False
    except ValueError as ex:
        if "EXPIRED" in str(ex):
            return True
        raise


def test_filtered_exception_catch_is_allowed():
    # Arrange
    basket = Basket()

    # Act
    was_caught = rejects_as_expired(basket, "EXPIRED")

    # Assert
    assert was_caught is True, "expired code exception should match filter"
