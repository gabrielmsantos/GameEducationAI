# Changelog

All notable changes to this package are documented here.

## [0.1.3] - 2026-12-29

### Fixed

- Select quiz items from the subfield chosen by UCB instead of independently
  choosing the lowest-mastery subfield.
- Grade quiz answers against a backend answer key without invoking the LLM
  assessment judge.
- Stop trusting client-provided quiz correctness.

### Added

- `QuizAnswerPayload` shared contract without an `IsCorrect` field.
- Backend quiz catalog configuration with accepted answers.

## [0.1.2] - 2026-12-28

### Changed

- Set the default P8 exploration constant `C` to `1`.
- Define `n_k` as the BKT observation count for subfield `k` and `N` as the
  total observation count.
- Move the intervention timing decision out of the UCB selector.
- Add configurable `Llm` and `MasteryThreshold` intervention deciders, with
  `Llm` as the P8-aligned default.

## [0.1.1] - 2026-12-28

### Fixed

- Persist subfield selection counts per player in the default state store.
- Increment `n_k` once for each completed non-wait adaptive decision while
  preserving event idempotency.
- Align the adaptive score with the P8 formula:
  `(1 - m_k) + C * sqrt(ln(N + 1) / (n_k + 1))`.
- Use selected-subfield mastery instead of mean reward in the adaptive policy.
- Prevent zero-count arms from receiving artificial infinite scores.

## [0.1.0] - 2026-12-13

### Added

- Shared observation, assessment, mastery, quiz and intervention contracts.
- Unity client with bounded in-memory buffering and retry support.
- Input helpers for game events, chat and quiz answers.
- Typed intervention dispatcher and handler API.
- ScriptableObject configuration.
- Basic integration sample.
- Unity 2022.3 package smoke test.
