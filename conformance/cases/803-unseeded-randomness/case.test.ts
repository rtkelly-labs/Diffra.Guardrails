import { expect, test } from "vitest";
import { Basket } from "./pricing";

test("the total is the price of one item", () => {
  // Arrange
  const price = Math.ceil(Math.random() * 100);
  const basket = new Basket({ prices: [price] });

  // Act
  const total = basket.total();

  // Assert
  expect(total, "one item costs its own price").toBe(price);
});
