# Wild dog search model

The wild dog uses sight and hearing to detect the player. `WildDogSearchAgent` only chooses search directions after a footstep is heard. `WildDogAI` still handles patrol, chase, attack, feeding, and retreat. If `searchModel` is empty, `WildDogAI` uses its rule based investigation.

## Result

Unity 6000.3.7f1, Unity ML-Agents 4.0.0, Python 3.10.22, `mlagents` 1.1.0, CPU PPO. Run `wild-dog-search-v4` completed 150,000 steps. The final model is `TetIsHome/Assets/Project/AI/WildDogSearch/WildDogSearch.onnx` (SHA-256 `43dd704d2d3126859a22ccfe02c59fd95a7204fba94fe3f5c172f0fac14abf96`) and is assigned to the `WildDog` prefab.

In the evaluation build, both policies ran 50 episodes with seed `42817`, sound error `5 m`, sight range `2.5 m`, and an 18-second limit. The starts matched for all 50 episodes:

| Policy | Found | Success rate |
| --- | ---: | ---: |
| Rule based baseline | 29 / 50 | 58% |
| `wild-dog-search-v4` model | 42 / 50 | 84% |

The old 8/50 baseline was caused by `NavMesh.SamplePosition` sampling one meter above the NavMesh while using a 0.75 m radius. The agent now subtracts `NavMeshAgent.baseOffset` from candidate height. The corrected arena uses a larger sound position error and a shorter sight confirmation range, so these new results replace the old baseline. The final model and baseline were evaluated in the same player build; all 50 dog, target, and sound starting positions matched. Outcomes varied by a few episodes between runs with identical starts, so use the paired result above. Raw training results and player logs remain local under `ML/results` and `ML/logs`.

## Reproduce

From the repository root on Windows:

```powershell
.\ML\build_wild_dog.ps1
.\ML\train_wild_dog.ps1 -RunId wild-dog-search-v4
.\ML\evaluate_wild_dog.ps1 -RunId wild-dog-search-v4 -Episodes 50
```

`build_wild_dog.ps1` creates a small Unity project under ignored `ML/.local` and builds the training player into `ML/builds`. This avoids importing unrelated game assets. `train_wild_dog.ps1` copies the player to an ASCII-only temporary path for Unity gRPC. PPO settings are in `ML/config/WildDogSearch.yaml`; checkpoints are saved every 10,000 steps. Resume an interrupted run with `-Resume`. Increase `max_steps` in the YAML before resuming a run that has already reached its limit.

`evaluate_wild_dog.ps1` imports the run's final ONNX into an inference build, runs heuristic and model modes on the same seeded episodes, checks their episode starts, and writes `ML/results/<run-id>/evaluation.json`. The committed ONNX is a copy of that run's final model. The arena measures search behavior; it is not a full gameplay scene test.
