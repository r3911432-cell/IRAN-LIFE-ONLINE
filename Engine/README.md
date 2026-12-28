# Engine setup

We are evaluating [SanAndreasUnity](https://github.com/in0finite/SanAndreasUnity) as an upstream Git submodule.

## Add the pinned upstream revision

Run these commands from the root of this repository in a terminal with Git installed:

```bash
git submodule add https://github.com/in0finite/SanAndreasUnity.git Engine/SanAndreasUnity
git -C Engine/SanAndreasUnity checkout f685c437f48721afc0787f27d22c85d96e8684c7
git add .gitmodules Engine/SanAndreasUnity
git commit -m "Add SanAndreasUnity engine baseline"
git push
```

This pins the engine pointer to the reviewed upstream commit rather than silently following future upstream changes.

To clone the finished repository with nested submodules:

```bash
git clone --recurse-submodules https://github.com/r3911432-cell/IRAN-LIFE-ONLINE.git
```

## Important

The upstream project requires separately owned GTA San Andreas data to run in its current form. Do not copy or publish GTA game files, maps, models, vehicles, audio, or other proprietary assets in this repository. Before redistributing upstream code, retain its MIT notice and review the separate license for every nested submodule and third-party dependency.

The GitHub integration could create this setup guide, but could not create the external Git submodule pointer directly. The commands above complete that one Git operation locally.
