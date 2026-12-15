import { enqueue, flushQueue, type QueuedJudge, type SendOutcome } from "../offlineQueue";

const item = (vin: string, result: "OK" | "NG" = "OK"): QueuedJudge => ({ id: vin, vin, result, defectCode: null, queuedAt: 0, attempts: 0 });

it("enqueue replaces a pending judgement for the same VIN", () => {
  const q = enqueue([item("A"), item("B")], { vin: "A", result: "NG", defectCode: "PT01" }, 5, "new");
  expect(q.map((i) => [i.vin, i.result, i.id])).toEqual([
    ["B", "OK", "B"],
    ["A", "NG", "new"],
  ]);
});

it("flushQueue stops at the first retryable failure to keep order, and drops rejected items", async () => {
  const outcomes: Record<string, SendOutcome> = {
    A: { status: "sent" },
    B: { status: "rejected", reason: "검사 진행 중 아님" },
    C: { status: "retry" },
    D: { status: "sent" },
  };
  const send = jest.fn(async (i: QueuedJudge) => outcomes[i.vin]!);
  const result = await flushQueue([item("A"), item("B"), item("C"), item("D")], send);

  expect(result.sent.map((i) => i.vin)).toEqual(["A"]);
  expect(result.rejected).toEqual([{ item: item("B"), reason: "검사 진행 중 아님" }]);
  expect(result.remaining.map((i) => [i.vin, i.attempts])).toEqual([
    ["C", 1],
    ["D", 0],
  ]);
  expect(send).toHaveBeenCalledTimes(3);
});
