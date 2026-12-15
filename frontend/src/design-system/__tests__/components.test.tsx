import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { createStore, Provider } from "jotai";
import { nowAtom } from "@/realtime/store";
import { ConfirmCommand } from "../ConfirmCommand";
import { DataAge, StatusLamp } from "../index";

function renderAge(now: number, lastAt: number | null) {
  const store = createStore();
  store.set(nowAtom, now);
  return render(
    <Provider store={store}>
      <DataAge lastAt={lastAt} />
    </Provider>,
  );
}

describe("DataAge", () => {
  it("shows LIVE for fresh data", () => {
    renderAge(10_000, 9_000);
    expect(screen.getByText("LIVE")).toBeInTheDocument();
  });

  it("marks stale data as 끊김 with elapsed time", () => {
    renderAge(100_000, 10_000);
    expect(screen.getByText("끊김")).toBeInTheDocument();
    expect(screen.getByText(/1분 전/)).toBeInTheDocument();
  });
});

it("StatusLamp exposes the state as text, not only color", () => {
  render(<StatusLamp status="ALARM" />);
  expect(screen.getByRole("status", { name: "상태 알람" })).toHaveTextContent("알람");
});

describe("ConfirmCommand", () => {
  it("requires a reason and explicit confirmation before running", async () => {
    const user = userEvent.setup();
    const onConfirm = jest.fn().mockResolvedValue(undefined);
    render(<ConfirmCommand label="재전송" title="연계 재전송" description="설명" requireReason onConfirm={onConfirm} />);

    await user.click(screen.getByRole("button", { name: "재전송" }));
    const run = screen.getByRole("button", { name: "실행" });
    expect(run).toBeDisabled();

    await user.click(screen.getByRole("checkbox"));
    expect(run).toBeDisabled();
    await user.type(screen.getByLabelText(/사유/), "ERP 복구 확인");
    expect(run).toBeEnabled();

    await user.click(run);
    expect(onConfirm).toHaveBeenCalledWith("ERP 복구 확인");
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it("keeps the dialog open and shows the server error", async () => {
    const user = userEvent.setup();
    render(<ConfirmCommand label="출고" title="출고" description="설명" onConfirm={() => Promise.reject(new Error("재고 없음"))} />);
    await user.click(screen.getByRole("button", { name: "출고" }));
    await user.click(screen.getByRole("checkbox"));
    await user.click(screen.getByRole("button", { name: "실행" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("재고 없음");
    expect(screen.getByRole("dialog")).toBeInTheDocument();
  });

  it("cannot be opened while disabled", () => {
    render(<ConfirmCommand label="재전송" title="t" description="d" disabled disabledReason="권한 없음" onConfirm={jest.fn()} />);
    expect(screen.getByRole("button", { name: "재전송" })).toBeDisabled();
  });
});
