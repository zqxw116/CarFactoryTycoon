# B exterior + A palette robot implementation plan

Goal: smooth B-style orange/graphite robot below 10,000 triangles. Preserve existing Unity joint transforms; remove marked base box. Screws use textures.

Architecture: versioned Blender source and per-joint FBX meshes from original Arm.fbx. Do not overwrite RobotArm/Rig_Arm_2..5 or controller settings. New plate contact is distinct from legacy Rig_End.

Spec: user-approved B design, A color, base box removal, <10k, reusable original joints.

- [x] Author PBR textures, rounded covers and caps; remove base box; reduce each source body mesh.
- [x] Keep original mesh-local coordinates and original rig pivots; provide mapping and legacy/new contact offset.
- [x] Inspect real whole/detail renders. Count all visible meshes and verify budget.
- [x] Reimport FBX, compare pivots and animate each joint independently. Verify three press pulses and source preservation.
- [x] Save versioned artifacts and update HANDOFF/DEV_HISTORY_LOG.

Review focus: units/mirroring; surface degradation; hidden old parts in export; vertex-heavy screws; old gripper contact mismatch.

Ruling: Unity currently plays. No .cs/live scene mutations. Preserve old control endpoint and explicitly expose new plate contact; do not claim identical attachment offsets.

Unity importer/render/runtime contact remain unverified: MCP reads failed during Play. No main scene or code changes. Offline rig/mesh/export checks passed.
