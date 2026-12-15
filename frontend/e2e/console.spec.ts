import { expect, test, type Page } from "@playwright/test";

async function login(page: Page, username = "admin", next = "/") {
  await page.goto(`/login?next=${encodeURIComponent(next)}`);
  await page.getByLabel("아이디").fill(username);
  await page.getByLabel("비밀번호").fill("demo");
  await page.getByRole("button", { name: "로그인" }).click();
  await page.waitForURL((url) => url.pathname === next);
}

test("unauthenticated users are redirected to login and the BFF rejects API calls", async ({ page, request }) => {
  await page.goto("/mes");
  await expect(page).toHaveURL(/\/login\?next=%2Fmes/);
  const res = await request.get("/api/core/kpi/quality");
  expect(res.status()).toBe(401);
});

test("overview streams live data from the demo plant", async ({ page }) => {
  await login(page);
  await expect(page.getByTestId("demo-badge")).toBeVisible();
  await expect(page.getByTestId("connection-status")).toHaveAttribute("data-state", "live");
  await expect(page.getByTestId("kpi-vehicles")).toContainText(/[1-9]\d*대/);
  await expect(page.getByTestId("factory-map").locator("canvas").first()).toBeVisible();
  await expect(page.getByTestId("kpi-ng-rate")).toContainText("%");
  await expect(page.getByTestId("inspection-feed").locator("li").first()).toBeVisible();
  await expect(page.getByTestId("current-user")).toContainText("admin");
});

test("tracking: select a vehicle and replay its history", async ({ page }) => {
  await login(page, "admin", "/tracking");
  const first = page.getByTestId("vehicle-list").getByRole("button").first();
  await expect(first).toBeVisible();
  await first.click();
  await expect(page).toHaveURL(/vin=KMH/);
  await expect(page.getByTestId("vehicle-detail")).toContainText("KMH");
  await page.getByRole("button", { name: "이력 불러오기" }).click();
  const slider = page.getByLabel("재생 위치");
  await expect(slider).toBeVisible();
  const before = await page.getByTestId("replay-time").textContent();
  await page.getByLabel("재생 속도").selectOption("60");
  await page.getByRole("button", { name: "재생" }).click();
  await expect(page.getByTestId("replay-time")).not.toHaveText(before ?? "");
});

test("alarm center: acknowledge an alarm through the BFF", async ({ page }) => {
  await login(page, "operator", "/alarms");
  const row = page.locator('[data-testid="alarm-row"][data-acked="false"]').first();
  await expect(row).toBeVisible({ timeout: 20_000 });
  const ack = page.waitForResponse((r) => r.url().includes("/api/core/alarms/") && r.request().method() === "PATCH");
  await row.getByRole("button", { name: "확인" }).click();
  expect((await ack).status()).toBe(204);
});

test("interfaces: resend a failed ERP message with two-step confirmation", async ({ page }) => {
  await login(page, "operator", "/interfaces");
  await expect(page.getByTestId("interface-flow")).toBeVisible();
  await page.getByRole("button", { name: "FAIL", exact: true }).click();
  const resendButton = page.getByTestId("if-table").getByRole("button", { name: "재전송" }).first();
  await expect(resendButton).toBeVisible({ timeout: 20_000 });
  await resendButton.click();
  const dialog = page.getByRole("dialog");
  await expect(dialog.getByRole("button", { name: "실행" })).toBeDisabled();
  await dialog.getByRole("checkbox").check();
  const resend = page.waitForResponse((r) => r.url().includes("/resend"));
  await dialog.getByRole("button", { name: "실행" }).click();
  expect((await resend).status()).toBe(202);
  await expect(dialog).toBeHidden();
});

test("operators cannot see admin-only tag registration", async ({ page }) => {
  await login(page, "operator", "/tags");
  await expect(page.getByTestId("tag-table")).toBeVisible();
  await expect(page.getByText("태그 등록 (관리자)")).toHaveCount(0);
});

test("falls back to REST polling when the realtime stream is unavailable", async ({ page }) => {
  await page.route("**/api/demo/stream**", (route) => route.abort());
  await login(page);
  await expect(page.getByTestId("connection-status")).toHaveAttribute("data-state", "polling", { timeout: 20_000 });
  await expect(page.getByTestId("connection-status")).toContainText("REST Polling");
});

test("terminal keeps judgements offline and sends them after recovery", async ({ page, context }) => {
  await login(page, "operator", "/terminal");
  const candidate = page.getByTestId("terminal-candidates").getByRole("button").first();
  await expect(candidate).toBeVisible({ timeout: 30_000 });
  await candidate.click();
  await context.setOffline(true);
  await page.getByRole("button", { name: "OK 합격" }).click();
  await expect(page.getByTestId("terminal-log")).toContainText("기기에 보관");
  await expect(page.getByText("전송 대기 1건")).toBeVisible();
  await context.setOffline(false);
  // 'online' 이벤트로 자동 전송된다.
  await expect(page.getByText("전송 대기 0건")).toBeVisible({ timeout: 20_000 });
  await expect(page.getByTestId("terminal-log")).toContainText(/전송 완료\(대기열\)|거부/);
});

test("MES, quality, equipment, inspections, twin and wall screens render", async ({ page }) => {
  await login(page);
  for (const [path, heading] of [
    ["/mes", "MES 생산"],
    ["/quality", "품질"],
    ["/equipment", "설비"],
    ["/inspections", "점검 센터"],
    ["/twin", "3D 디지털 트윈"],
  ] as const) {
    await page.goto(path);
    await expect(page.getByRole("heading", { level: 1, name: heading })).toBeVisible();
  }
  await page.goto("/inspections");
  await expect(page.getByTestId("inspection-table").locator("tbody tr").first()).toBeVisible();
  await page.goto("/twin");
  await expect(page.getByTestId("twin-canvas").locator("canvas")).toBeVisible();
  await page.goto("/wall");
  await expect(page.getByTestId("wall")).toContainText("SmartFactory 관제");
});
