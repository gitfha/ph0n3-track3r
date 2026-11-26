package com.ph0n3.ev3;

import android.bluetooth.BluetoothAdapter;
import android.bluetooth.BluetoothDevice;
import android.bluetooth.BluetoothSocket;

import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.lang.reflect.Method;
import java.util.ArrayList;
import java.util.List;
import java.util.Set;
import java.util.UUID;

/**
 * Minimal Bluetooth Classic (SPP) bridge to a LEGO EV3 running stock firmware.
 * Unity compiles .java files in Assets/Plugins/Android automatically;
 * C# talks to it through AndroidJavaObject (see EV3Link.cs).
 */
public class EV3Bluetooth {
    private static final UUID SPP = UUID.fromString("00001101-0000-1000-8000-00805F9B34FB");

    private BluetoothSocket socket;
    private InputStream in;
    private OutputStream out;
    private volatile String state = "idle";

    public String getState() { return state; }

    /** Paired devices as "name|MAC". */
    public String[] pairedNames() {
        BluetoothAdapter a = BluetoothAdapter.getDefaultAdapter();
        if (a == null) return new String[0];
        Set<BluetoothDevice> bonded = a.getBondedDevices();
        List<String> names = new ArrayList<String>();
        for (BluetoothDevice d : bonded) names.add(d.getName() + "|" + d.getAddress());
        return names.toArray(new String[0]);
    }

    /** Connects in a background thread; poll getState() from C#. */
    public void connectAsync(final String nameOrAddress) {
        state = "connecting";
        new Thread(new Runnable() {
            public void run() {
                try {
                    connect(nameOrAddress);
                    state = "connected";
                } catch (Exception e) {
                    state = "error: " + e.getMessage();
                    close();
                }
            }
        }).start();
    }

    private void connect(String nameOrAddress) throws Exception {
        BluetoothAdapter a = BluetoothAdapter.getDefaultAdapter();
        if (a == null) throw new IOException("no Bluetooth adapter");
        if (!a.isEnabled()) throw new IOException("Bluetooth is off");
        BluetoothDevice dev = null;
        for (BluetoothDevice d : a.getBondedDevices()) {
            if (nameOrAddress.equals(d.getName()) || nameOrAddress.equals(d.getAddress())) { dev = d; break; }
        }
        if (dev == null) throw new IOException("not paired: " + nameOrAddress);

        try {
            socket = dev.createRfcommSocketToServiceRecord(SPP);
            socket.connect();
        } catch (IOException first) {
            // Some phone/EV3 combinations only work with the raw RFCOMM channel 1.
            try { if (socket != null) socket.close(); } catch (IOException ignored) {}
            Method m = dev.getClass().getMethod("createRfcommSocket", int.class);
            socket = (BluetoothSocket) m.invoke(dev, 1);
            socket.connect();
        }
        in = socket.getInputStream();
        out = socket.getOutputStream();
    }

    /** Send a complete packet, no reply expected. */
    public synchronized void write(byte[] packet) throws IOException {
        if (out == null) throw new IOException("not connected");
        out.write(packet);
        out.flush();
    }

    /** Send a packet and return the reply WITHOUT its 2-byte length prefix. */
    public synchronized byte[] request(byte[] packet, int timeoutMs) throws IOException {
        if (out == null) throw new IOException("not connected");
        while (in.available() > 0) in.read();          // drop stale bytes
        out.write(packet);
        out.flush();
        long deadline = System.currentTimeMillis() + timeoutMs;
        byte[] lenBytes = readFully(2, deadline);
        int len = (lenBytes[0] & 0xFF) | ((lenBytes[1] & 0xFF) << 8);
        return readFully(len, deadline);
    }

    private byte[] readFully(int n, long deadline) throws IOException {
        byte[] buf = new byte[n];
        int got = 0;
        while (got < n) {
            if (in.available() > 0) {
                int r = in.read(buf, got, n - got);
                if (r < 0) throw new IOException("connection closed");
                got += r;
            } else {
                if (System.currentTimeMillis() > deadline) throw new IOException("reply timeout");
                try { Thread.sleep(2); } catch (InterruptedException ignored) {}
            }
        }
        return buf;
    }

    public void close() {
        try { if (socket != null) socket.close(); } catch (IOException ignored) {}
        socket = null; in = null; out = null;
        if (!state.startsWith("error")) state = "idle";
    }
}
