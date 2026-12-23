import { expect, test } from "vitest";

function labelFor(status: number): string {
  let label: string;
  switch (status) {
    case 1:
      label = "Active";
      break;
    case 2:
      label = "Paused";
      break;
    default:
      label = "Closed";
      break;
  }
  return label;
}

test("switch statement mutates procedural variable", () => {
  // Arrange
  const status = 2;

  // Act
  const label = labelFor(status);

  // Assert
  expect(label, "status two corresponds to paused").toBe("Paused");
});
