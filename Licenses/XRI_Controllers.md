# XR menu controller models

Source: installed Unity XR Interaction Toolkit **3.0.9**, Starter Assets.
Upstream: https://docs.unity3d.com/Packages/com.unity.xr.interaction.toolkit@3.0/manual/samples-starter-assets.html

Copied the supplied UniversalController FBX, Left/Right controller prefabs,
Controller_Grey/White materials, AO texture and ControllerAnimator script.
Geometry, native prefab transforms, left/right mirroring and colours are preserved.
Asset GUIDs are remapped to avoid collisions with future sample imports.
Animator input references are changed to direct left/right trigger, grip and stick bindings.
Controller models follow OpenXR device (grip) pose; the selection ray follows aim pose.
Runtime material copies retain the supplied PBR appearance but draw after the overlay menu panels.
The optional sample rig, locomotion and interaction systems are not imported.

Unity Companion License for Unity-dependent projects; original copyright/license notice:
`Unity/DeepSignal/Assets/DeepSignal/ThirdParty/XRIControllers/LICENSE.md`.
