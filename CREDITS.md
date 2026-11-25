# Credits

## Pebble shapes

Pebble shapes are derived from "Lowpoly Rocks" by Loïc Norgeot (https://sketchfab.com/norgeotloic), photogrammetry scans of beach
pebbles and stones collected at Moguériec, Brittany, France, licensed under
[CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).
Source: https://sketchfab.com/3d-models/lowpoly-rocks-free-download-76a820b39ae44a44981facde1ce2947d
The scans are used as radius tables (`PebbleShapeLibrary`), not as the rendered meshes (changes
were made). The app's overlay carries the same credit (plan 17).

## Reference photos

Beaches and pebbles photographed by the author. The photographs are not redistributed, with one exception: the
island and the far shore on la grève's horizon (`unity/Assets/LaisseLeLisse/Backdrops`) are cut out of one of them by
`tools/horizon/cut_island.py`.

## Satchel

Modelled in Blender by `tools/blender/satchel.py`. Textures from [ambientCG](https://ambientcg.com), licensed
[CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/): Leather 033 A (the leather) and Fabric 036 (the
lining canvas), 2K JPG sets; the mask maps are packed from their roughness (and ambient occlusion) by `tools/pack_mask.py`.

## The hand

The first-person hand and arm are the Civilian Arms Pack by Ironbelly Studios, bought on the Unity Asset Store. It
ships inside the built apps, as its licence allows; its files are not part of the public repository.

## Typeface

- Josefin Sans (Light and Regular, version 2.000) by Santiago Orozco, Copyright 2010 The Josefin Sans Project Authors, https://github.com/ThomasJockin/JosefinSansFont-master, SIL Open Font License 1.1: every word the app shows. The two files in `unity/Assets/LaisseLeLisse/Fonts` are the upstream static files, unmodified; the licence's text is `unity/Assets/StreamingAssets/Licenses/JosefinSans-OFL.txt` and goes into every build.

## Sounds

All recordings are public domain ([CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/)).

- "Waves Hallsands Beach Mid Afternoon" by leesparey, https://freesound.org/people/leesparey/sounds/653396/, CC0 1.0: the waves and the far sea of la grève (backwash on shingle).
- "Seaside_TrévouTréguignec_Closer" by nicotep, https://freesound.org/people/nicotep/sounds/727488/, [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/): the waves and the far sea of la crique (a Breton shore).
- The same recording, cut at other places, is the water of la mer de lait (the night beach): same author, same licence.
- "Atlantic waves at sandy beach, ondas do mar na praia, Wellen am Strand" by Panamatom, https://freesound.org/people/Panamatom/sounds/334145/, CC0 1.0: the waves and the far sea of la grande plage.
- "Wind_grass_sheep_Ouessant" by nicotep, https://freesound.org/people/nicotep/sounds/569321/, CC0 1.0: the wind on la crique and la grande plage.
- "Herring Gull passing over roof" by genghisattenborough, https://freesound.org/people/genghisattenborough/sounds/744592/, CC0 1.0: three of the gull calls.
- "XC707075 - European Herring Gull - Larus argentatus" by Sonothèque ADVL (via xeno-canto), https://commons.wikimedia.org/wiki/File:XC707075_-_European_Herring_Gull_-_Larus_argentatus.mp3, CC0 1.0: three of the gull calls.
- "Stone Scrape - Rock on Rock Rubbing" by NikoletB, https://freesound.org/people/NikoletB/sounds/846425/, CC0 1.0: the sound of the stroke.
- "Foley_Rocks_Stones_Impacts_Mono" by Nox_Sound, https://freesound.org/people/Nox_Sound/sounds/567701/, CC0 1.0: clicks of a pebble set down.
- "pebbles in the hand" by Dalibor, https://freesound.org/people/Dalibor/sounds/34174/, CC0 1.0: clicks of a pebble set down.
- "Hard Impact on Sand" by Elements-Library, https://freesound.org/people/Elements-Library/sounds/683788/, CC0 1.0: the soft thud of a stone on sand.
- "LETHRCreak_Leather Belt Short Creak 01" by itmightgetloud (365 Days of Sound), https://freesound.org/people/itmightgetloud/sounds/751281/, CC0 1.0: the creak of the satchel.
- "Rock Skip" by bevibeldesign, https://freesound.org/people/bevibeldesign/sounds/350430/, CC0 1.0: two of the ticks of a pebble skimming the sea (itself its uploader's edit of the CC0 plop 178732 by jc144940, below).
- "Rock Skip Half-Fail" by bevibeldesign, https://freesound.org/people/bevibeldesign/sounds/350431/, CC0 1.0 (an edit of CC0 splashes by jc144940 and VacekH): two of the ticks of a pebble skimming the sea.
- "Rock In Water Splash-Plop 1.aif" by jc144940, https://freesound.org/people/jc144940/sounds/178735/, CC0 1.0: a plop of a pebble sinking.
- "Rock In Water Splash-Plop 2.aif" by jc144940, https://freesound.org/people/jc144940/sounds/178736/, CC0 1.0: a plop of a pebble sinking.
- "Rock In Water Splash-Plop 3.aif" by jc144940, https://freesound.org/people/jc144940/sounds/178732/, CC0 1.0: a plop of a pebble sinking.

- "Sandpipers North Sea" by loup_sakurafu, https://freesound.org/people/loup_sakurafu/sounds/750544/, CC0 1.0: the sanderlings' calls.

The recordings were cut, looped and levelled by `tools/audio/build_audio.py` from `tools/audio/sources.json`.

## The night sky

- Yale Bright Star Catalogue, 5th revised edition (BSC5), by Dorrit Hoffleit and Wayne H. Warren Jr., 1991, http://tdc-www.harvard.edu/catalogs/bsc5.html, public domain: the places, magnitudes and colours of the 9 096 stars drawn at night.
- "Deep Star Maps 2020" (milkyway_2020_4k.exr), NASA/Goddard Space Flight Center Scientific Visualization Studio, https://svs.gsfc.nasa.gov/4851, with Gaia DR2 data: ESA/Gaia/DPAC: the Milky Way's map (credit required).

Both were prepared by `tools/sky/build_sky.py` from `tools/sky/sources.json` (the star catalogue as a small binary file, the map halved to 2048 x 1024).
