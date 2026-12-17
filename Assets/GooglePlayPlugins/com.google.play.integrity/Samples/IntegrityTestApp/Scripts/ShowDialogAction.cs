// Copyright 2026 Google LLC
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     https://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System.Collections;
using Google.Play.Common;
using UnityEngine;
using ProjectSpark.Gameplay;
using UnityEngine.UI;

namespace Google.Play.Integrity.Samples.IntegrityTestApp
{
    /// <summary>
    /// Provides controls and status displays for testing Play Integrity dialogs.
    /// </summary>
    public class ShowDialogAction : MonoBehaviour
    {
        public Text integrityApiStatusText;
        public Button showDialogClassicButton;
        public Button showDialogStandardButton;

        private IntegrityManagerV2 _integrityManager;
        private StandardIntegrityManagerV2 _standardIntegrityManager;

        // See https://developer.android.com/google/play/integrity/reference/com/google/android/play/core/integrity/model/IntegrityDialogTypeCode
        // for supported dialog types.
        private const int GET_LICENSED_DIALOG = 1;
        private const int GET_INTEGRITY_DIALOG = 4;

        void Start()
        {
            showDialogClassicButton.onClick.AddListener(ButtonShowDialogClassic);
            showDialogStandardButton.onClick.AddListener(ButtonShowDialogStandard);

            _integrityManager = new IntegrityManagerV2();
            _standardIntegrityManager = new StandardIntegrityManagerV2();
            Debug.Log("Integrity test app started");
        }

        private void Update()
        {
            if (!Debug.isDebugBuild) return;
            if (SparkBenchPointer.KeyDown(KeyCode.C))
            {
                StartCoroutine(ShowDialogClassicModeCo());
            }

            if (SparkBenchPointer.KeyDown(KeyCode.S))
            {
                StartCoroutine(ShowDialogStandardModeCo());
            }
        }

        private void AppendStatusLog(string statusLog)
        {
            Debug.Log(statusLog);
            if (integrityApiStatusText != null)
            {
                integrityApiStatusText.text += statusLog + "\n";
            }
        }

        private void ButtonShowDialogClassic()
        {
            AppendStatusLog("Start Show Dialog (Classic) flow");
            StartCoroutine(ShowDialogClassicModeCo());
        }

        private void ButtonShowDialogStandard()
        {
            AppendStatusLog("Start Show Dialog (Standard) flow");
            StartCoroutine(ShowDialogStandardModeCo());
        }

        IEnumerator ShowDialogClassicModeCo()
        {
            var nonce = FakeIntegrityVerifierServer.GenerateNonce(42);
            AppendStatusLog("Nonce = " + nonce);
            AppendStatusLog("CloudProjectNumber = " + AppConfig.CLOUD_PROJECT_NUMBER);
            var tokenRequest = new IntegrityTokenRequest(nonce, AppConfig.CLOUD_PROJECT_NUMBER);
            var requestIntegrityTokenOperation =
                _integrityManager.RequestIntegrityToken(tokenRequest);

            yield return requestIntegrityTokenOperation;

            IntegrityDialogRequest dialogRequest;
            PlayAsyncOperation<IntegrityDialogResponseCode, IntegrityServiceError> showDialogOperation;
            using (var activity = UnityPlayerHelper.GetCurrentActivity())
            {
                // Route into the new V2 Dialog Builder depending on Success/Error outcome
                if (requestIntegrityTokenOperation.IsSuccessful)
                {
                    var tokenResponse = requestIntegrityTokenOperation.GetResult();
                    dialogRequest = new IntegrityDialogRequest(tokenResponse, activity, GET_LICENSED_DIALOG);
                }
                else
                {
                    var error = requestIntegrityTokenOperation.Error;
                    AppendStatusLog("IntegrityAsyncOperation failed. Attempting remediation via dialog...");
                    dialogRequest = new IntegrityDialogRequest(error, activity, GET_INTEGRITY_DIALOG);
                }

                AppendStatusLog("ShowDialog Request initiated");
                showDialogOperation = _integrityManager.ShowDialog(dialogRequest);
            }

            yield return showDialogOperation;
            if (!showDialogOperation.IsSuccessful)
            {
                AppendStatusLog("ShowDialogAsyncOperation failed with error: " + showDialogOperation.Error.ErrorCode);
                yield break;
            }

            AppendStatusLog("ShowDialogAsyncOperation succeeded with response: " + showDialogOperation.GetResult());
        }

        IEnumerator ShowDialogStandardModeCo()
        {
            AppendStatusLog("CloudProjectNumber = " + AppConfig.CLOUD_PROJECT_NUMBER);
            var prepareIntegrityTokenRequest = new PrepareIntegrityTokenRequest(AppConfig.CLOUD_PROJECT_NUMBER);
            var prepareIntegrityTokenOperation =
                _standardIntegrityManager.PrepareIntegrityToken(prepareIntegrityTokenRequest);

            yield return prepareIntegrityTokenOperation;

            PlayAsyncOperation<IntegrityDialogResponseCode, StandardIntegrityError> showDialogOperation = null;

            // Check if the Preparation phase failed
            if (prepareIntegrityTokenOperation.Error != null && prepareIntegrityTokenOperation.Error.ErrorCode != StandardIntegrityErrorCode.NoError)
            {
                AppendStatusLog("PrepareIntegrityTokenAsyncOperation failed. Attempting remediation via dialog...");
                using (var activity = UnityPlayerHelper.GetCurrentActivity())
                {
                    var dialogRequest = new StandardIntegrityDialogRequest(prepareIntegrityTokenOperation.Error, activity, GET_INTEGRITY_DIALOG);
                    AppendStatusLog("ShowDialog Request initiated (from prepare error)");
                    showDialogOperation = _standardIntegrityManager.ShowDialog(dialogRequest);
                }
            }
            else
            {
                // Preparation succeeded, continue to Request phase
                var tokenProvider = prepareIntegrityTokenOperation.GetResult();
                var requestHash = "replace-with-your-request-hash";
                var standardIntegrityTokenRequest = new StandardIntegrityTokenRequest(requestHash);
                var standardIntegrityTokenOperation = tokenProvider.Request(standardIntegrityTokenRequest);

                yield return standardIntegrityTokenOperation;

                using (var activity = UnityPlayerHelper.GetCurrentActivity())
                {
                    StandardIntegrityDialogRequest dialogRequest;
                    if (standardIntegrityTokenOperation.IsSuccessful)
                    {
                        var tokenResponse = standardIntegrityTokenOperation.GetResult();
                        dialogRequest = new StandardIntegrityDialogRequest(tokenResponse, activity, GET_LICENSED_DIALOG);
                    }
                    else
                    {
                        var error = standardIntegrityTokenOperation.Error;
                        AppendStatusLog("StandardIntegrityTokenAsyncOperation failed. Attempting remediation via dialog...");
                        dialogRequest = new StandardIntegrityDialogRequest(error, activity, GET_INTEGRITY_DIALOG);
                    }

                    AppendStatusLog("ShowDialog Request initiated");
                    showDialogOperation = _standardIntegrityManager.ShowDialog(dialogRequest);
                }
            }

            if (showDialogOperation != null)
            {
                yield return showDialogOperation;

                if (!showDialogOperation.IsSuccessful)
                {
                    AppendStatusLog("StandardShowDialogAsyncOperation failed with error: " + showDialogOperation.Error.ErrorCode);
                    yield break;
                }

                AppendStatusLog("StandardShowDialogAsyncOperation succeeded with response: " + showDialogOperation.GetResult());
            }
        }
    }
}