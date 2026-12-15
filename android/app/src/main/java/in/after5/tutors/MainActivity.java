package in.after5.tutors;

import android.os.Bundle;
import com.getcapacitor.BridgeActivity;

public class MainActivity extends BridgeActivity {
    @Override public void onCreate(Bundle savedInstanceState) {
        registerPlugin(After5GooglePlugin.class);
        super.onCreate(savedInstanceState);
    }
}
