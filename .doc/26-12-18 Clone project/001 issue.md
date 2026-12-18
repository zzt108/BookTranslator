# Issue — Clone a project to translate it with another profile

> there should be a way to clone a project to use a different profile to translate.

Decisions (Phase 1 discussion):

- The clone copies the source (with supporting sources), settings and glossary; the translated title and the authors go too.
- The run state is not copied (`chunks/`, `run.json`, `accepted.json`, `output/`, `archive/`).
- The trial chunks (`trials/`) are copied, so the clone can compare them with its new translation.
- A Clone button on the project page opens a small panel: pick the profile, edit the title, confirm.
- Example Mapping: yes.
