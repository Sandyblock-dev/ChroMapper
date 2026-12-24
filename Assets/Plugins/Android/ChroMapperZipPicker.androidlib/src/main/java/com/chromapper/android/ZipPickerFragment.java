package com.chromapper.android;

import android.app.Activity;
import android.app.Fragment;
import android.content.Intent;
import android.net.Uri;

import com.unity3d.player.UnityPlayer;

import java.io.File;
import java.io.FileOutputStream;
import java.io.InputStream;
import java.util.UUID;

public class ZipPickerFragment extends Fragment {
    private static final String FRAGMENT_TAG = "ChroMapperZipPicker";
    private static final int REQUEST_CODE = 4197;
    private static final long MAXIMUM_PICKED_FILE_SIZE = 1024L * 1024 * 1024;
    private String callbackObject;

    public static void open(Activity activity, String callbackObject) {
        if (activity == null || activity.isFinishing()) {
            return;
        }

        android.app.FragmentManager manager = activity.getFragmentManager();
        if (manager.findFragmentByTag(FRAGMENT_TAG) != null) {
            return;
        }

        ZipPickerFragment fragment = new ZipPickerFragment();
        fragment.callbackObject = callbackObject;
        fragment.setRetainInstance(true);
        manager.beginTransaction().add(fragment, FRAGMENT_TAG).commitAllowingStateLoss();
        manager.executePendingTransactions();

        Intent intent = new Intent(Intent.ACTION_OPEN_DOCUMENT);
        intent.addCategory(Intent.CATEGORY_OPENABLE);
        intent.setType("*/*");
        intent.putExtra(Intent.EXTRA_MIME_TYPES, new String[] {
                "application/zip", "application/x-zip-compressed", "application/octet-stream"
        });
        intent.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);
        try {
            fragment.startActivityForResult(intent, REQUEST_CODE);
        } catch (Exception exception) {
            UnityPlayer.UnitySendMessage(callbackObject, "OnZipPickerResult", "ERROR:" + exception.getMessage());
            manager.beginTransaction().remove(fragment).commitAllowingStateLoss();
        }
    }

    @Override
    public void onActivityResult(int requestCode, int resultCode, Intent data) {
        super.onActivityResult(requestCode, resultCode, data);
        if (requestCode != REQUEST_CODE) {
            return;
        }

        String result = "CANCELLED";
        if (resultCode == Activity.RESULT_OK && data != null && data.getData() != null) {
            try {
                result = copyToCache(data.getData());
            } catch (Exception exception) {
                result = "ERROR:" + exception.getMessage();
            }
        }

        UnityPlayer.UnitySendMessage(callbackObject, "OnZipPickerResult", result);
        getFragmentManager().beginTransaction().remove(this).commitAllowingStateLoss();
    }

    private String copyToCache(Uri uri) throws Exception {
        Activity activity = getActivity();
        if (activity == null) {
            throw new IllegalStateException("The app closed before the selected file could be read.");
        }

        File destination = new File(activity.getCacheDir(), "chromapper-import-" + UUID.randomUUID() + ".zip");
        try {
            try (InputStream input = activity.getContentResolver().openInputStream(uri);
                 FileOutputStream output = new FileOutputStream(destination)) {
                if (input == null) {
                    throw new IllegalStateException("The selected file could not be opened.");
                }

                byte[] buffer = new byte[8192];
                int count;
                long totalCopied = 0;
                while ((count = input.read(buffer)) != -1) {
                    totalCopied += count;
                    if (totalCopied > MAXIMUM_PICKED_FILE_SIZE) {
                        throw new IllegalStateException("The selected ZIP exceeds the 1 GB import limit.");
                    }
                    output.write(buffer, 0, count);
                }
            }
        } catch (Exception exception) {
            destination.delete();
            throw exception;
        }

        return "SUCCESS:" + destination.getAbsolutePath();
    }
}
