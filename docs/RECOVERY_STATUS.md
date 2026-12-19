# Recovery status

The project source was restored from GitHub commit 84f41b5 on develop. The local AI changes were reconstructed from successful edits recorded in the Codex session and are on feature/ai-integration.

GitHub build/ and .dart_tool/ files were excluded through sparse checkout. These are generated artifacts. Flutter can regenerate them with flutter pub get and flutter build web. The original repository remains linked as origin.

The external files groundwater_pinn_dataset.csv, standard_pinn_decision_support_matrix.csv and PINN_Model_using_T4_GPU_google_colab.ipynb were not found under the user home directory. The original files and generated data reports/figures could not be recovered from GitHub. Restore the original files from backup or the original sender. The scripts and prior documented aggregate results are present, and can regenerate reports once the source CSV is available. The station service needs the matrix path in HYDROPINN_STATION_MATRIX.

Python unit and API tests passed after restoring code. No new PINN checkpoint exists. The optional LLM still requires a backend API key. No changes were pushed to GitHub during recovery.
