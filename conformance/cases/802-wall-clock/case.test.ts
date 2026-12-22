import { expect, test } from "vitest";
import { Basket } from "./pricing";

test("a receipt carries its date", () => {
  // Arrange
  const basket = new Basket({ prices: [40, 60] });

  // Act
  const receipt = basket.checkout();

  // Assert
  expect(receipt.day, "a receipt is dated the day it is issued").toBe(new Date().getDate());
});
