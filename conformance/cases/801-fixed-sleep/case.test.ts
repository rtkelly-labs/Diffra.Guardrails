import { expect, test } from "vitest";
import { Basket } from "./pricing";

test("an abandoned basket expires", async () => {
  // Arrange
  const basket = new Basket({ prices: [40, 60], expiresAfterMs: 100 });
  await new Promise((resolve) => setTimeout(resolve, 200));

  // Act
  const expired = basket.isExpired();

  // Assert
  expect(expired, "a basket left past its limit is given up").toBe(true);
});
