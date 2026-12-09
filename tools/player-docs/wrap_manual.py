"""Turns the Player's Manual, exported from its doc as an HTML fragment, into the page and the PDF that go in the downloads.

    python wrap_manual.py <exported fragment.html> [--note "a line shown under the title"]

The byline (date and author) is replaced with a plain "Updated" line, so nobody's name goes out with the game.
The PDF is printed from the page by Microsoft Edge, which every Windows 11 machine has.
"""
import datetime, os, re, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
NAME = "Tristinwold Player's Manual"
EDGE = r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"

STYLE = """
:root { color-scheme: light; }
body { font: 16px/1.55 Georgia, 'Times New Roman', serif; color: #1f1b16; background: #fbf7ee; max-width: 46rem; margin: 0 auto; padding: 2rem 1.25rem 4rem; }
h1 { font-size: 2.1rem; margin: 0 0 .2rem; color: #4a2f12; }
h2 { font-size: 1.45rem; margin: 2.2rem 0 .5rem; padding-top: .6rem; border-top: 2px solid #c9a35a; color: #4a2f12; }
h3 { font-size: 1.12rem; margin: 1.4rem 0 .3rem; color: #5b3a17; }
p { margin: .5rem 0; }
.updated { color: #6b5a44; font-style: italic; }
.note { background: #f3e7c9; border-left: 4px solid #c9a35a; padding: .6rem .9rem; margin: 1rem 0 0; }
table { border-collapse: collapse; width: 100%; margin: .7rem 0 1rem; font-size: .93rem; }
th, td { border: 1px solid #d9c9a6; padding: .35rem .55rem; text-align: left; vertical-align: top; }
th { background: #efe2c2; }
td p, th p, li p { margin: 0; }
code { font-family: Consolas, monospace; background: #efe6d2; padding: 0 .25rem; border-radius: 3px; }
ul, ol { padding-left: 1.4rem; }
nav { columns: 2; font-size: .95rem; margin: 1rem 0 0; }
nav a { color: #5b3a17; text-decoration: none; display: block; padding: .1rem 0; }
@media (max-width: 34rem) { nav { columns: 1; } table { font-size: .85rem; } }
@media print { body { background: #fff; max-width: none; padding: 0; font-size: 11pt; } h2 { break-after: avoid; } h3 { break-after: avoid; } tr { break-inside: avoid; } nav a { color: #000; } }
@page { margin: 16mm 15mm; }
"""


def build(fragment, note):
    body = fragment.strip()
    # The title stays; the byline paragraph right under it (a date chip and a mention) is dropped.
    body = re.sub(r"(</h1>)\s*<p>\s*<time\b.*?</p>", r"\1", body, count=1, flags=re.S)
    if re.search(r'data-atom="mention"', body):
        sys.exit("a mention is still in the text: take it out before this goes into a download")
    today = datetime.date.today()
    under = f'<p class="updated">Updated {today.day} {today.strftime("%B %Y")}.</p>'
    if note:
        under += f'<p class="note">{note}</p>'
    contents = "".join(f'<a href="#{i}">{t}</a>' for i, t in re.findall(r'<h2 id="([^"]+)">(.*?)</h2>', body))
    body = body.replace("</h1>", f"</h1>{under}<nav>{contents}</nav>", 1)
    return f'<!DOCTYPE html>\n<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">' \
           f'<title>{NAME}</title><style>{STYLE}</style></head><body>\n{body}\n</body></html>\n'


def main():
    args = sys.argv[1:]
    note = None
    if "--note" in args:
        i = args.index("--note")
        note = args[i + 1]
        del args[i:i + 2]
    page = build(open(args[0], encoding="utf-8").read(), note)
    out = os.path.join(HERE, NAME + ".html")
    open(out, "w", encoding="utf-8", newline="\n").write(page)
    pdf = os.path.join(HERE, NAME + ".pdf")
    if os.path.exists(pdf):
        os.remove(pdf)
    subprocess.run([EDGE, "--headless=new", "--disable-gpu", "--no-pdf-header-footer", f"--print-to-pdf={pdf}", "file:///" + out.replace("\\", "/")],
                   check=False, capture_output=True, timeout=120)
    print(out, os.path.getsize(out))
    print(pdf, os.path.getsize(pdf) if os.path.exists(pdf) else "NOT MADE")


if __name__ == "__main__":
    main()
