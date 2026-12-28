"""Keeps every font size of the game in one place, UI/TextSizes.uss, so that the setting "Larger text" can change them all at once.

    python Tools/text_sizes.py

In the stylesheets a size is written as var(--text-14). This turns a plain "font-size: 14px" into that, gives every size that
is used its line in TextSizes.uss, and writes the sizes for each step of the setting. A size that must not grow, such as a
letter drawn into a small picture, has the comment /* stays */ behind it.

Small text grows by the whole step. Large text (over FULL) only grows by as many pixels as text of that size: a heading can
be read already, and one that grew by 40% would push everything else off the page.
"""
import glob
import os
import re

HERE = os.path.dirname(os.path.abspath(__file__))
UI = os.path.join(HERE, "..", "PachariGame", "Assets", "Pachari", "UI")
TARGET = "TextSizes.uss"
STEPS = [110, 125, 140]  # GameSettings.TextSizes has the same
FULL = 16

PLAIN = re.compile(r"font-size:\s*(\d+)px(?!\s*;?\s*/\* stays \*/)(\s*;?)")
USED = re.compile(r"var\(--text-(\d+)\)")


def main():
    used, changed = set(), 0
    for path in sorted(glob.glob(os.path.join(UI, "*.[ut]ss"))):
        if os.path.basename(path) == TARGET:
            continue
        old = open(path, encoding="utf-8", newline="").read()
        new, count = PLAIN.subn(r"font-size: var(--text-\1)\2", old)
        if count:
            open(path, "w", encoding="utf-8", newline="").write(new)
            changed += count
        used |= {int(size) for size in USED.findall(new)}

    out = ["/* Written by Tools/text_sizes.py: do not edit by hand. Every font size of the game, and how large it is at each step of the setting \"Larger text\". */"]
    for step in [100] + STEPS:
        out.append(":root {" if step == 100 else f".text-{step} {{")
        for size in sorted(used):
            out.append(f"    --text-{size}: {round(size + min(size, FULL) * (step - 100) / 100, 1):g}px;")
        out.append("}")
    with open(os.path.join(UI, TARGET), "w", encoding="utf-8", newline="\n") as file:
        file.write("\n".join(out) + "\n")
    print(f"{changed} sizes changed, {len(used)} sizes -> {TARGET}")


if __name__ == "__main__":
    main()
