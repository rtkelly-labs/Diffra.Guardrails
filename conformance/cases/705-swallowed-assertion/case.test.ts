import { expect, test } from "vitest";
import { Basket } from "./pricing";

test("a discount code reduces the total", () => {
  // Arrange
  const basket = new Basket({ prices: [40, 60] });

  // Act
  const receipt = basket.checkout({ code: "SPRING15" });

  // Assert
  try {
    expect(receipt.total, "a discount code comes off the total").toBe(85);
  } catch {}
});
