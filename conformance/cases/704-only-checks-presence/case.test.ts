import { expect, test } from "vitest";
import { Basket } from "./pricing";

test("a discount code gives a receipt", () => {
  // Arrange
  const basket = new Basket({ prices: [40, 60] });

  // Act
  const receipt = basket.checkout({ code: "SPRING15" });

  // Assert
  expect(receipt, "a discounted checkout still gives a receipt").toBeDefined();
});
