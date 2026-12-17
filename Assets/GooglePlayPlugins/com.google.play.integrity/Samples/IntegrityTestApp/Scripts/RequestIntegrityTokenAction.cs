// Copyright 2021 Google LLC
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
    /// Provides controls and status displays for requesting integrity tokens via Integrity API.
    /// </summary>
    public class RequestIntegrityTokenAction : MonoBehaviour
    {
        public Text integrityApiStatusText;
        public Button requestIntegrityTokenButton;
        public Button requestStandardIntegrityTokenButton;

        private IntegrityManagerV2 _integrityManager;
        private StandardIntegrityManagerV2 _standardIntegrityManager;

        void Start()
        {
            requestIntegrityTokenButton.onClick.AddListener(ButtonRequestIntegrityToken);
            requestStandardIntegrityTokenButton.onClick.AddListener(ButtonRequestStandardIntegrityToken);
            _integrityManager = new IntegrityManagerV2();
            _standardIntegrityManager = new StandardIntegrityManagerV2();
            Debug.Log("Integrity test app started");
        }

        private void Update()
        {
            if (!Debug.isDebugBuild) return;
            // Provides an interface to test via key press.
            if (SparkBenchPointer.KeyDown(KeyCode.A))
            {
                StartCoroutine(RequestIntegrityTokenCo());
            }

            if (SparkBenchPointer.KeyDown(KeyCode.B))
            {
                StartCoroutine(RequestStandardIntegrityTokenCo());
            }
        }

        private void AppendStatusLog(string statusLog)
        {
            Debug.Log(statusLog);
            integrityApiStatusText.text += statusLog + "\n";
        }

        private void ButtonRequestIntegrityToken()
        {
            AppendStatusLog("Start RequestIntegrityToken flow");
            StartCoroutine(RequestIntegrityTokenCo());
        }

        private void ButtonRequestStandardIntegrityToken()
        {
            AppendStatusLog("Start RequestStandardIntegrityToken flow");
            StartCoroutine(RequestStandardIntegrityTokenCo());
        }

        IEnumerator RequestIntegrityTokenCo()
        {
            var nonce = FakeIntegrityVerifierServer.GenerateNonce(42);
            AppendStatusLog("Nonce = " + nonce);
            // Apps exclusively distributed outside of Google Play and SDKs also have to specify their
            // Google Cloud project number. Apps on Google Play should link their Cloud project in the
            // Play Console and then do not need to set it in the request.
            AppendStatusLog("CloudProjectNumber = " + AppConfig.CLOUD_PROJECT_NUMBER);
            var tokenRequest = new IntegrityTokenRequest(nonce, AppConfig.CLOUD_PROJECT_NUMBER);
            var requestIntegrityTokenOperation =
                _integrityManager.RequestIntegrityToken(tokenRequest);

            yield return requestIntegrityTokenOperation;

            if (requestIntegrityTokenOperation.Error != null && requestIntegrityTokenOperation.Error.ErrorCode != IntegrityErrorCode.NoError)
            {
                AppendStatusLog("IntegrityAsyncOperation failed with error: " + requestIntegrityTokenOperation.Error.ErrorCode);
                yield break;
            }

            var tokenResponse = requestIntegrityTokenOperation.GetResult();
            var jwtToken = tokenResponse.Token;

            if (jwtToken == null)
            {
                AppendStatusLog("IntegrityAsyncOperation succeeded, but token is null.");
                yield break;
            }

            AppendStatusLog("IntegrityAsyncOperation succeeded with token: " + jwtToken);

            var decryptionResponse = FakeIntegrityVerifierServer.DecryptAndVerify(jwtToken);
            AppendStatusLog("Decryption response: " + decryptionResponse.ToString());
        }

        IEnumerator RequestStandardIntegrityTokenCo()
        {
            AppendStatusLog("CloudProjectNumber = " + AppConfig.CLOUD_PROJECT_NUMBER);
            var prepareIntegrityTokenRequest = new PrepareIntegrityTokenRequest(AppConfig.CLOUD_PROJECT_NUMBER);
            var prepareIntegrityTokenOperation =
                _standardIntegrityManager.PrepareIntegrityToken(prepareIntegrityTokenRequest);

            yield return prepareIntegrityTokenOperation;

            if (prepareIntegrityTokenOperation.Error != null && prepareIntegrityTokenOperation.Error.ErrorCode != StandardIntegrityErrorCode.NoError)
            {
                AppendStatusLog("PrepareIntegrityTokenAsyncOperation failed with error: " +
                                prepareIntegrityTokenOperation.Error.ErrorCode);
                yield break;
            }

            var tokenProvider = prepareIntegrityTokenOperation.GetResult();
            // When you're checking a user action in your app with the Play Integrity API, you can
            // leverage the requestHash field to mitigate against tampering attacks
            var requestHash = "2cp24z...";
            var standardIntegrityTokenRequest = new StandardIntegrityTokenRequest(requestHash);
            var standardIntegrityTokenOperation = tokenProvider.Request(standardIntegrityTokenRequest);

            yield return standardIntegrityTokenOperation;

            if (standardIntegrityTokenOperation.Error != null && standardIntegrityTokenOperation.Error.ErrorCode != StandardIntegrityErrorCode.NoError)
            {
                AppendStatusLog("StandardIntegrityTokenAsyncOperation failed with error: " +
                                standardIntegrityTokenOperation.Error.ErrorCode);
                yield break;
            }

            var tokenResponse = standardIntegrityTokenOperation.GetResult();
            var encryptedToken = tokenResponse.Token;

            if (encryptedToken == null)
            {
                AppendStatusLog("StandardIntegrityAsyncOperation succeeded, but token is null.");
                yield break;
            }

            AppendStatusLog("StandardIntegrityAsyncOperation succeeded with token: " + encryptedToken);

            var decryptionResponse = FakeIntegrityVerifierServer.DecryptAndVerify(encryptedToken);
            AppendStatusLog("Decryption response: " + decryptionResponse.ToString());
        }
    }
}