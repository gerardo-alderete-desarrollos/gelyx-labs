import type { ReactNode } from "react";

type Block =
  | { kind: "heading"; text: string }
  | { kind: "paragraph"; text: string }
  | { kind: "list"; ordered: boolean; items: string[] }
  | { kind: "quote"; text: string }
  | { kind: "table"; header: string[]; rows: string[][] }
  | { kind: "rule" };

/** Minimal inline markdown: bold, italic and code. */
function inline(text: string, keyPrefix = ""): ReactNode[] {
  const parts = text.split(/(\*\*[^*]+\*\*|\*[^*]+\*|`[^`]+`)/g).filter(Boolean);
  return parts.map((part, index) => {
    const key = `${keyPrefix}${index}`;
    if (part.startsWith("**") && part.endsWith("**")) return <strong key={key}>{part.slice(2, -2)}</strong>;
    if (part.startsWith("`") && part.endsWith("`")) return <code key={key} className="rounded bg-muted px-1 text-[0.85em]">{part.slice(1, -1)}</code>;
    if (part.startsWith("*") && part.endsWith("*") && part.length > 2) return <em key={key}>{part.slice(1, -1)}</em>;
    return part;
  });
}

function parse(markdown: string): Block[] {
  const lines = markdown.replace(/\r\n/g, "\n").split("\n");
  const blocks: Block[] = [];
  let index = 0;
  while (index < lines.length) {
    const trimmed = lines[index].trim();
    if (!trimmed) { index += 1; continue; }
    if (/^#{1,6}\s/.test(trimmed)) {
      blocks.push({ kind: "heading", text: trimmed.replace(/^#{1,6}\s+/, "") });
      index += 1;
      continue;
    }
    if (/^(-{3,}|\*{3,}|_{3,})$/.test(trimmed)) {
      blocks.push({ kind: "rule" });
      index += 1;
      continue;
    }
    if (trimmed.startsWith(">")) {
      const parts: string[] = [];
      while (index < lines.length && lines[index].trim().startsWith(">")) {
        parts.push(lines[index].trim().replace(/^>\s?/, ""));
        index += 1;
      }
      blocks.push({ kind: "quote", text: parts.join(" ") });
      continue;
    }
    if (trimmed.startsWith("|")) {
      const rows: string[] = [];
      while (index < lines.length && lines[index].trim().startsWith("|")) {
        rows.push(lines[index].trim());
        index += 1;
      }
      const cells = rows.map((row) => row.replace(/^\|/, "").replace(/\|$/, "").split("|").map((cell) => cell.trim()));
      const filtered = cells.filter((row) => !row.every((cell) => /^:?-{2,}:?$/.test(cell)));
      if (filtered.length > 0) blocks.push({ kind: "table", header: filtered[0], rows: filtered.slice(1) });
      continue;
    }
    const listMatch = /^([-*+]|\d+[.)])\s+/.exec(trimmed);
    if (listMatch) {
      const ordered = /\d/.test(listMatch[1]);
      const items: string[] = [];
      while (index < lines.length) {
        const itemMatch = /^([-*+]|\d+[.)])\s+(.*)$/.exec(lines[index].trim());
        if (!itemMatch) break;
        items.push(itemMatch[2]);
        index += 1;
      }
      blocks.push({ kind: "list", ordered, items });
      continue;
    }
    const paragraph: string[] = [];
    while (index < lines.length) {
      const line = lines[index].trim();
      if (!line || /^(#{1,6}\s|\||>|-{3,})/.test(line) || /^([-*+]|\d+[.)])\s+/.test(line)) break;
      paragraph.push(line);
      index += 1;
    }
    blocks.push({ kind: "paragraph", text: paragraph.join(" ") });
  }
  return blocks;
}

/** Renders the assistant markdown as React elements (never raw HTML). */
export function ChatMarkdown({ content }: { content: string }) {
  const blocks = parse(content);
  return (
    <div className="space-y-2">
      {blocks.map((block, index) => {
        switch (block.kind) {
          case "heading":
            return <p key={index} className="font-semibold">{inline(block.text, `${index}-`)}</p>;
          case "rule":
            return <hr key={index} className="border-border" />;
          case "quote":
            return <blockquote key={index} className="border-l-2 border-border pl-3 text-muted-foreground">{inline(block.text, `${index}-`)}</blockquote>;
          case "list":
            return block.ordered
              ? <ol key={index} className="list-decimal space-y-1 pl-5">{block.items.map((item, itemIndex) => <li key={itemIndex}>{inline(item, `${index}-${itemIndex}-`)}</li>)}</ol>
              : <ul key={index} className="list-disc space-y-1 pl-5">{block.items.map((item, itemIndex) => <li key={itemIndex}>{inline(item, `${index}-${itemIndex}-`)}</li>)}</ul>;
          case "table":
            return (
              <div key={index} className="overflow-x-auto">
                <table className="w-full border-collapse text-xs">
                  <thead>
                    <tr>
                      {block.header.map((cell, cellIndex) => (
                        <th key={cellIndex} className="border border-border bg-muted/50 px-2 py-1 text-left font-medium">{inline(cell, `${index}-h-${cellIndex}-`)}</th>
                      ))}
                    </tr>
                  </thead>
                  <tbody>
                    {block.rows.map((row, rowIndex) => (
                      <tr key={rowIndex}>
                        {row.map((cell, cellIndex) => (
                          <td key={cellIndex} className="border border-border px-2 py-1 align-top">{inline(cell, `${index}-${rowIndex}-${cellIndex}-`)}</td>
                        ))}
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            );
          default:
            return <p key={index}>{inline(block.text, `${index}-`)}</p>;
        }
      })}
    </div>
  );
}
