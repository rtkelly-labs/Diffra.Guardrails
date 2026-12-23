import { expect, test } from "vitest";
import { Basket } from "./pricing";

function rejectsAsExpired(basket: Basket, code: string): boolean {
  try {
    basket.applyCode(code);
    return false;
  } catch (ex: any) {
    if (ex?.message?.includes("EXPIRED")) {
      return true;
    }
    throw ex;
  }
}

test("filtered exception catch is allowed", () => {
  // Arrange
  const basket = new Basket();

  // Act
  const wasCaught = rejectsAsExpired(basket, "EXPIRED");

  // Assert
  expect(wasCaught, "expired code exception should match filter").toBe(true);
});
