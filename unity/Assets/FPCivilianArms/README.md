# The hand is not in this repository

The first-person hand and arm of the game are the "Civilian Arms Pack" (first-person arms, bare male hands) by
Ironbelly Studios, bought on the Unity Asset Store. The store's licence lets a built game ship them; it does not let
their source files be published. So this folder is empty here, and the project does not build without them.

To build the game yourself: buy the pack on the Unity Asset Store, import it into the project, and move its content
into this folder (`unity/Assets/FPCivilianArms`) so that the folders `FPHands`, `FPArms_Animations` and `_MainPrefab`
sit directly under it. The scene builder (`BeachSceneBuilder`) looks for the bare male arms there.

The apps of the Releases page are built with the pack and can be played as they are.
