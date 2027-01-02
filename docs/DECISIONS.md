# Decision Register (ADRs)
All are proposals pending team approval unless explicitly noted. Record date, owner, tradeoffs and reversal cost in PRs.
| ADR | Proposal | Reason / consequence |
|---|---|---|
| 001 | Unity URP vs Godot/Unreal, spike before pin | Mobile and 3D workflow; evaluate build size, frame budget, license and team skill |
| 002 | Single-axis fixed-step simulation | Playable drag-racing core first; test sim authority independently |
| 003 | Go modular monolith + PG/Redis | Reduce operational burden; split when load justifies |
| 004 | Git + Git LFS; public repo presently | Review commercial redistribution, permissions and private asset storage |
| 005 | Original fictional vehicles and assets | Avoid licensed assets or recognizable copying; design review |
| 006 | Two-lane economy, no redeemable credits | Fairness and simpler initial compliance; no financial features in MVP |
| 007 | Optional Canopy testnet adapter | Chain R&D independent of gameplay; upstream capability spike before implementation |
| 008 | Android/Windows first, iOS smoke on macOS | Validate performance/controls; iOS store policy gate |
| 009 | English engineering docs, Spanish/English game UX | Cross-team collaboration; team may choose bilingual docs |
| 010 | No project license until contributor agreement | Public visibility not license grant; ownership, commercial splits, trademarks and contributions require explicit team agreement |
| 012 | Pin Unity 6000.3.31f1 LTS + URP 17.3.0 (RVK-002 spike) | Windows IL2CPP and Android ARM64 development builds succeed; 6000.7 LTS is too recent; mobile device metrics and iOS build still pending |
| 013 | uGUI + TextMeshPro screens built from code for the prototype | No hand-edited UI scenes while RVK-019 is open; replace after wireframe approval |
| 014 | Rivals matched by quarter-mile time category and class rules adapted from real drag racing | Fair races without hidden advantages; category limits are provisional balance |
| 015 | Parts, setup and records belong to each car; cars not owned can be test driven without rewards | Old saves migrate to the Kairo C1 |
| 016 | Looks (paint, wheels, plate, flag) never change times; only wheel designs cost credits, once for all cars | Personal bond without pay-to-win; plates are local only, so online play will need moderation |
| 017 | Offline knockout cups: eight drivers, one run per round, free entry, setup locked; trophies stay with the car | Pride in one car without stakes; the first title of each class and category pays five wins, repeats pay one. Closing the game during a run only repeats that round |
| 018 | Inter 4.1 (SIL OFL 1.1) as interface font, flat opaque panels, orange fill only for the main action | One readable system on small phones; static font atlases keep only the characters in use |
| 019 | Four graphics levels (Low, Medium, High, Ultra), automatic by default and chosen by the player if wanted | One build for weak and strong devices; levels change looks only, never times. Automatic moves one level between scenes from measured frame times |
| 020 | Own car paint shader built on the URP Lit includes, with the extra layers behind one global keyword | Strong devices get coat and flakes; weak ones keep the previous cost. It depends on URP internals, so check it after every URP update |
| 011 | Name REVKORA and RVK are working titles | No legal clearance claimed; confirm marks/domains before marketing |
