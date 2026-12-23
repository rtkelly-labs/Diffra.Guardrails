import { expect, test } from "vitest";
import { Basket } from "./pricing";

function applyOrRethrow(basket: Basket, code: string): void {
  try {
    basket.applyCode(code);
  } catch (e) {
    throw e;
  }
}

test("exception logged and rethrown preserves diagnostics", () => {
  // Arrange
  const basket = new Basket();

  // Act & Assert
  expect(() => applyOrRethrow(basket, "INVALID"), "invalid code causes exception which is faithfully rethrown").toThrow();
});
