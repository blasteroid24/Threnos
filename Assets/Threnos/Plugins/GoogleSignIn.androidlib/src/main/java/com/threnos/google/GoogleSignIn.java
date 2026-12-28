package com.threnos.google;

import android.app.Activity;
import androidx.annotation.NonNull;
import androidx.core.content.ContextCompat;
import androidx.credentials.ClearCredentialStateRequest;
import androidx.credentials.Credential;
import androidx.credentials.CredentialManager;
import androidx.credentials.CredentialManagerCallback;
import androidx.credentials.GetCredentialRequest;
import androidx.credentials.GetCredentialResponse;
import androidx.credentials.exceptions.ClearCredentialException;
import androidx.credentials.exceptions.GetCredentialCancellationException;
import androidx.credentials.exceptions.GetCredentialException;
import androidx.credentials.exceptions.GetCredentialProviderConfigurationException;
import androidx.credentials.exceptions.NoCredentialException;
import com.google.android.libraries.identity.googleid.GetSignInWithGoogleOption;
import com.google.android.libraries.identity.googleid.GoogleIdTokenCredential;

/** Shows Google's own list of accounts and gives back the proof of who was chosen. */
public final class GoogleSignIn {
    private GoogleSignIn() {
    }

    public interface Listener {
        void onToken(String token);

        /** @param kind "cancelled", "no-google" or "unknown". */
        void onFault(String kind, String message);
    }

    public static void ask(Activity activity, String webClientId, Listener listener) {
        activity.runOnUiThread(() -> askNow(activity, webClientId, listener));
    }

    /** So that the next player is asked which account they want. */
    public static void forget(Activity activity) {
        CredentialManager.create(activity).clearCredentialStateAsync(
            new ClearCredentialStateRequest(), null, ContextCompat.getMainExecutor(activity),
            new CredentialManagerCallback<Void, ClearCredentialException>() {
                @Override
                public void onResult(Void nothing) {
                }

                @Override
                public void onError(@NonNull ClearCredentialException exception) {
                    android.util.Log.w("Threnos", "Google did not forget the account.", exception);
                }
            });
    }

    private static void askNow(Activity activity, String webClientId, Listener listener) {
        GetCredentialRequest request = new GetCredentialRequest.Builder()
            .addCredentialOption(new GetSignInWithGoogleOption.Builder(webClientId).build())
            .build();
        CredentialManager.create(activity).getCredentialAsync(
            activity, request, null, ContextCompat.getMainExecutor(activity),
            new CredentialManagerCallback<GetCredentialResponse, GetCredentialException>() {
                @Override
                public void onResult(GetCredentialResponse response) {
                    Credential credential = response.getCredential();
                    try {
                        listener.onToken(GoogleIdTokenCredential.createFrom(credential.getData()).getIdToken());
                    } catch (RuntimeException exception) {
                        listener.onFault("unknown", credential.getType() + ": " + exception);
                    }
                }

                @Override
                public void onError(@NonNull GetCredentialException exception) {
                    listener.onFault(kindOf(exception), exception.toString());
                }
            });
    }

    private static String kindOf(GetCredentialException exception) {
        if (exception instanceof GetCredentialCancellationException) return "cancelled";
        if (exception instanceof NoCredentialException || exception instanceof GetCredentialProviderConfigurationException) return "no-google";
        return "unknown";
    }
}
