# Canopy Integration — research and testnet specification
Status: proposal, no chain deployed, no token issued. Blockchain is optional – a failed chain must not prevent offline racing.

## Decision to validate (spike)
Canopy nested chain/plugin model is the candidate, not a promise of built-in NFT standards. Review current Canopy SDK, plugin lifecycle, state transition validation, genesis, validator committee, finality, RPC auth, fees, governance and upgrade paths against a pinned upstream commit. Compare reusing an authorized existing nested chain vs isolated REVKORA testnet. Start with mock adapter; no production Canoliq dependency. Do not assume EVM/MetaMask or ERC-721 support; test chain-specific signing/address format. Go plugin if supported; otherwise select supported runtime via ADR. No fork/deploy until reviewed.

## Sources to verify at spike time
- Canopy docs: https://canopy-network.gitbook.io/docs/
- Canopy upstream: https://github.com/canopy-network/canopy
- Plugin tutorial: https://github.com/canopy-network/canopy/blob/main/plugin/typescript/TUTORIAL.md
- TypeScript SDK: https://github.com/canopy-network/canopy-ts
Pin version/commit and record exact capabilities; these links are research starting points, not tested APIs.

## Test asset semantics
Token name RVK is provisional/test-only, integer units, no peg or monetary claim. Unique non-fungible asset-like vehicle record {chainId, assetId, ownerAddress, definitionId, definitionVersion, metadataHash, schemaVersion, issuedAtHeight, nonce, status}. No proprietary binary assets, personally identifying data or untrusted URLs on-chain. Hash immutable canonical metadata; history and performance are game-side attestations, never confuse asset title with actual vehicle ownership or copyright.
Proposed transaction commands:
- registerDefinition (authorized issuer, hash, version)
- mintVehicle (issuer only, unique ID, owner)
- transferVehicle (owner signature, nonce)
- createListing / cancelListing (owner signature, lock + expiration)
- buyListing (atomic ownership transfer and integer fee settlement on testnet)
- queryAsset / queryListing and finalized checkpoint
Names are domain commands, not claims of current Canopy RPC. Atomic price/fee/owner consistency; rejected unauthorized/replayed transactions; prohibit transfer while locked except agreed state transition. Define upgrade governance and test permission model before live network. No random rewards, wagers, redemption, bridge or external exchange.

## Adapter and event flow
ChainAdapter: getAsset, submitSignedTx, getTxStatus, streamFinalizedEvents or poll from checkpoint, verify ownership. Start mock/unit tests, then isolated local multi-node chain. Backend uses explicit pending/submitted/finalized/failed state; only final ownership grants market entitlement. Idempotency keys, authenticated user intent, canonical signing payload chainId/domain/nonce/expiry; verify amount and destination before signing. Worker persists outbox and tx hash, replays events with unique chainId/height/eventIndex, handles missed/reread events without double spend. Define finality from upstream protocol, not arbitrary block count. Reconcile ledger/ownership and alert on mismatch. No client authoritative grants. Recovery for RPC outage, stale price, transaction failure, restart, mismatched metadata. Freeze market during divergence; gameplay remains available.
Use wallet connector with external/user-controlled test keys wherever supported. If considering custody, require separate security/compliance approval, no keys logged, offline backup and key rotation/recovery. Do not commit seed phrases.

## Testnet acceptance
Pinned upstream version + runnable local network instructions; isolated chain ID/genesis/test keys; approved test issuer; create/mint/transfer/query; duplicate/invalid signature and unauthorized transfer rejected; atomic buy and cancel/expiry test; restart/replay checkpoint idempotency; RPC disconnect, conflicting spend and reconciliation; observability of block height/finality lag/tx failure. Document constraints, performance and threat model. No mainnet/monetary value unless later legal, audit, platform, privacy, operations and governance gates pass. 
