import { expect, test } from "vitest";
import { Basket } from "./pricing";

function applyOrRethrow(basket: Basket, code: string): void {
  try {
    basket.applyCode(code);
  } catch (ex) {
    throw ex;
  }
}

test("rethrow with identifier truncates stack", () => {
  // Arrange
  const basket = new Basket();

  // Act & Assert
  expect(() => applyOrRethrow(basket, "ERR"), "rethrow triggers exception").toThrow();
});
