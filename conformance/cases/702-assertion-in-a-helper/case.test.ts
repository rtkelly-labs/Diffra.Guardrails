import { expect, test } from "vitest";
import { Basket, type Receipt } from "./pricing";

test("a discount code reduces the total", () => {
  // Arrange
  const basket = new Basket({ prices: [40, 60] });

  // Act
  const receipt = basket.checkout({ code: "SPRING15" });

  // Assert
  assertTotal(receipt, 85);
});

function assertTotal(receipt: Receipt, expected: number) {
  expect(receipt.total, "a discount code comes off the total").toBe(expected);
}
