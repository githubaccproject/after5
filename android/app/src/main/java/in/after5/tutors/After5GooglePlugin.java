package in.after5.tutors;

import android.net.Uri;
import android.os.CancellationSignal;
import androidx.core.content.ContextCompat;
import androidx.credentials.ClearCredentialStateRequest;
import androidx.credentials.Credential;
import androidx.credentials.CredentialManager;
import androidx.credentials.CredentialManagerCallback;
import androidx.credentials.CustomCredential;
import androidx.credentials.GetCredentialRequest;
import androidx.credentials.GetCredentialResponse;
import androidx.credentials.exceptions.ClearCredentialException;
import androidx.credentials.exceptions.GetCredentialCancellationException;
import androidx.credentials.exceptions.GetCredentialException;
import com.getcapacitor.JSObject;
import com.getcapacitor.Plugin;
import com.getcapacitor.PluginCall;
import com.getcapacitor.PluginMethod;
import com.getcapacitor.annotation.CapacitorPlugin;
import com.google.android.libraries.identity.googleid.GetSignInWithGoogleOption;
import com.google.android.libraries.identity.googleid.GoogleIdTokenCredential;

@CapacitorPlugin(name = "After5Google")
public class After5GooglePlugin extends Plugin {
    private CancellationSignal pending;

    private boolean trustedPage(PluginCall call) {
        Uri uri = Uri.parse(getBridge().getWebView().getUrl());
        boolean trusted = "https".equals(uri.getScheme()) &&
            ("localhost".equals(uri.getHost()) || "after5tutors.in".equals(uri.getHost()));
        if (!trusted) call.reject("Open sign-in from the After5 app.");
        return trusted;
    }

    @PluginMethod
    public void signIn(PluginCall call) {
        getActivity().runOnUiThread(() -> {
            if (!trustedPage(call)) return;
            if (pending != null) { call.reject("Google sign-in is already open."); return; }
            String clientId = call.getString("clientId", "");
            String nonce = call.getString("nonce", "");
            if (!clientId.endsWith(".apps.googleusercontent.com") || !nonce.matches("[A-F0-9]{64}")) {
                call.reject("Google sign-in is awaiting configuration."); return;
            }
            try {
                GetSignInWithGoogleOption option = new GetSignInWithGoogleOption.Builder(clientId).setNonce(nonce).build();
                GetCredentialRequest request = new GetCredentialRequest.Builder().addCredentialOption(option).build();
                pending = new CancellationSignal();
                CredentialManager.create(getContext()).getCredentialAsync(getActivity(), request, pending,
                    ContextCompat.getMainExecutor(getContext()), new CredentialManagerCallback<GetCredentialResponse, GetCredentialException>() {
                        @Override public void onResult(GetCredentialResponse response) {
                            pending = null;
                            try {
                                Credential credential = response.getCredential();
                                if (!(credential instanceof CustomCredential) || !GoogleIdTokenCredential.TYPE_GOOGLE_ID_TOKEN_CREDENTIAL.equals(credential.getType())) {
                                    call.reject("Google did not return a sign-in credential."); return;
                                }
                                String idToken = GoogleIdTokenCredential.createFrom(credential.getData()).getIdToken();
                                JSObject result = new JSObject(); result.put("idToken", idToken); call.resolve(result);
                            } catch (Exception e) { call.reject("Google sign-in could not be completed. Please try again."); }
                        }
                        @Override public void onError(GetCredentialException error) {
                            pending = null;
                            call.reject(error instanceof GetCredentialCancellationException ? "Sign-in cancelled. You can try again." :
                                "Google sign-in is unavailable. Check your connection or contact After5 support.");
                        }
                    });
            } catch (Exception e) { pending = null; call.reject("Google sign-in is unavailable. Please try again."); }
        });
    }

    @PluginMethod
    public void signOut(PluginCall call) {
        getActivity().runOnUiThread(() -> {
            if (!trustedPage(call)) return;
            CredentialManager.create(getContext()).clearCredentialStateAsync(new ClearCredentialStateRequest(), null,
                ContextCompat.getMainExecutor(getContext()), new CredentialManagerCallback<Void, ClearCredentialException>() {
                    @Override public void onResult(Void result) { call.resolve(); }
                    @Override public void onError(ClearCredentialException error) { call.reject("Google sign-out could not complete."); }
                });
        });
    }

    @Override protected void handleOnDestroy() {
        if (pending != null) { pending.cancel(); pending = null; }
        super.handleOnDestroy();
    }
}
