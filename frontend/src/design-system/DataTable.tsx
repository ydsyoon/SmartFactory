"use client";

import clsx from "clsx";
import type { ReactNode } from "react";

export interface Column<T> {
  key: string;
  header: ReactNode;
  cell: (row: T) => ReactNode;
  className?: string;
}

export function DataTable<T>({
  columns,
  rows,
  rowKey,
  empty = "데이터가 없습니다.",
  maxHeight = 420,
  rowClassName,
  testId,
}: {
  columns: Column<T>[];
  rows: readonly T[];
  rowKey: (row: T) => string | number;
  empty?: ReactNode;
  maxHeight?: number;
  rowClassName?: (row: T) => string | undefined;
  testId?: string;
}) {
  return (
    <div className="overflow-auto rounded border border-border" style={{ maxHeight }} data-testid={testId}>
      <table className="w-full border-collapse text-sm">
        <thead className="sticky top-0 z-10 bg-surface-2">
          <tr>
            {columns.map((c) => (
              <th key={c.key} scope="col" className={clsx("px-2 py-1.5 text-left text-xs font-semibold text-muted", c.className)}>
                {c.header}
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {rows.length === 0 ? (
            <tr>
              <td colSpan={columns.length} className="px-2 py-6 text-center text-muted">
                {empty}
              </td>
            </tr>
          ) : (
            rows.map((row) => (
              <tr key={rowKey(row)} className={clsx("border-t border-border", rowClassName?.(row))}>
                {columns.map((c) => (
                  <td key={c.key} className={clsx("px-2 py-1.5 align-middle", c.className)}>
                    {c.cell(row)}
                  </td>
                ))}
              </tr>
            ))
          )}
        </tbody>
      </table>
    </div>
  );
}
