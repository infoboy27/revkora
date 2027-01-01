# Risk Register & Release Controls
Phase 1 decisions are provisional. Not legal advice; counsel in relevant jurisdictions and platform review required before any real-value feature.

| Risk | Severity | Control / gate |
|---|---|---|
| Trademark or familiar vehicle design | High | Search exact/similar names, domain and marks before launch; original designs, license manifests, review |
| Public repo and IP | High | No secrets/paid assets/confidential plans; team agrees contributor IP, permissions, license and revenue rights privately; no assumed open-source license |
| Store restrictions on NFT gameplay | High | Game playable without tokens; no NFT-gated gameplay on iOS; storefront-specific approval; do not attempt to bypass rules |
| Crypto custody/AML/consumer/tax | High | Testnet only; specialist legal review, data/identity scope, risk controls; no live transfers or sale until clearance |
| Real-value wagering / loot boxes | High | No wagers or staking of assets for real-value prizes, no paid chance; non-redeemable practice rewards |
| Economy exploits and cheating | High | Authenticated authoritative race, append-only ledger, idempotency, audit/abuse monitoring, rollback and market pause |
| Key loss / chain outage | High | No keys committed; mock adapter, test wallet/recovery, outbox and reconciliation; graceful offline gameplay |
| Mobile frame/memory limits | High | Original modular assets, LOD and profiling, device matrix; performance gate |
| Schedule and uncertain licenses | Medium | Small staged MVP, team approves scope, provenance checklist, no inferred AI-output rights |
| Social harm/privacy | High | Minimal telemetry, consent, account deletion, moderation/report/block, age-rating review and regional privacy review |

## Platform research starting points
Apple App Review Guidelines 3.1, 3.1.5 and 5.3: https://developer.apple.com/app-store/review/guidelines/
Google Play blockchain-based content: https://support.google.com/googleplay/android-developer/answer/13607354
Google Play real-money gaming rules: https://support.google.com/googleplay/android-developer/answer/9877032
USPTO clearance: https://www.uspto.gov/trademarks/search/comprehensive-clearance-search-similar-trademarks
WIPO Global Brand Database: https://www.wipo.int/en/web/global-brand-database/index
ONAPI: https://www.onapi.gov.do/
These references must be rechecked at implementation/release; no compliance certification implied. Escalate conflicts to product owner and qualified advisors. No assumption of approval based on web/PC distribution.
