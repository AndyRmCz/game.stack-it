package com.stackit.nativeplugin;

import android.app.Activity;
import android.app.PendingIntent;
import android.content.ActivityNotFoundException;
import android.content.BroadcastReceiver;
import android.content.ClipData;
import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;
import android.content.IntentFilter;
import android.net.Uri;
import android.os.Build;

import androidx.core.content.FileProvider;

import java.io.File;
import java.util.Locale;

/**
 * Native share sheet (ACTION_SEND), plus direct shares to one app (H5). The attached file (the
 * challenge card, a .png) is shared through a FileProvider content:// URI, typed by its extension.
 * A direct share whose app isn't installed falls back to the sheet. The sheet reports the app the
 * player picked to Unity (OnShareChosen, "|package") for the share_app telemetry.
 */
public final class ShareBridge {
    private static final String INSTAGRAM = "com.instagram.android";
    // TikTok ships under two package names depending on the region.
    private static final String[] TIKTOK = { "com.zhiliaoapp.musically", "com.ss.android.ugc.trill" };
    private static final String CHOSEN = "com.stackit.nativeplugin.SHARE_CHOSEN";
    private static BroadcastReceiver chosenReceiver;

    private ShareBridge() {}

    /** Straight into TikTok's own share flow with the card and the text (no SDK: no auto hashtag). */
    public static void shareToTikTok(final Activity activity, final String text, final String filePath) {
        activity.runOnUiThread(() -> {
            Uri uri = fileUri(activity, filePath);
            for (String pkg : TIKTOK) {
                Intent intent = new Intent(Intent.ACTION_SEND);
                intent.setPackage(pkg);
                intent.putExtra(Intent.EXTRA_TEXT, text);
                attach(intent, uri, filePath);
                try {
                    activity.startActivity(intent);
                    return;
                } catch (ActivityNotFoundException ignored) {
                    // try the other package, then the sheet
                }
            }
            share(activity, text, filePath);
        });
    }

    /**
     * Instagram's official "Sharing to Stories" intent: the card as the story's background.
     * Needs the Facebook App ID registered for this app (source_application).
     */
    public static void shareToInstagramStory(final Activity activity, final String facebookAppId, final String text,
                                             final String filePath) {
        activity.runOnUiThread(() -> {
            Uri uri = fileUri(activity, filePath);
            if (uri == null || facebookAppId == null || facebookAppId.isEmpty()) {
                share(activity, text, filePath);
                return;
            }
            Intent intent = new Intent("com.instagram.share.ADD_TO_STORY");
            intent.putExtra("source_application", facebookAppId);
            intent.setDataAndType(uri, mimeType(filePath));
            intent.setPackage(INSTAGRAM);
            intent.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);
            activity.grantUriPermission(INSTAGRAM, uri, Intent.FLAG_GRANT_READ_URI_PERMISSION);
            try {
                activity.startActivity(intent);
            } catch (ActivityNotFoundException e) {
                share(activity, text, filePath);
            }
        });
    }

    private static Uri fileUri(Activity activity, String filePath) {
        File file = filePath == null || filePath.isEmpty() ? null : new File(filePath);
        if (file == null || !file.exists()) return null;
        return FileProvider.getUriForFile(activity, activity.getPackageName() + ".stackit.fileprovider", file);
    }

    /** image/png for the challenge card; anything else is sent untyped. */
    static String mimeType(String path) {
        return path != null && path.toLowerCase(Locale.ROOT).endsWith(".png") ? "image/png" : "application/octet-stream";
    }

    private static void attach(Intent intent, Uri uri, String path) {
        if (uri == null) {
            intent.setType("text/plain");
            return;
        }
        intent.setType(mimeType(path));
        intent.putExtra(Intent.EXTRA_STREAM, uri);
        intent.setClipData(ClipData.newRawUri("", uri));
        intent.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);
    }

    public static void share(final Activity activity, final String text, final String filePath) {
        activity.runOnUiThread(() -> {
            Intent intent = new Intent(Intent.ACTION_SEND);
            intent.putExtra(Intent.EXTRA_TEXT, text);
            File file = filePath == null || filePath.isEmpty() ? null : new File(filePath);
            if (file != null && file.exists()) {
                String authority = activity.getPackageName() + ".stackit.fileprovider";
                Uri uri = FileProvider.getUriForFile(activity, authority, file);
                intent.setType(mimeType(filePath));
                intent.putExtra(Intent.EXTRA_STREAM, uri);
                intent.setClipData(ClipData.newRawUri("", uri));
                intent.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);
            } else {
                intent.setType("text/plain");
            }
            activity.startActivity(chooser(activity, intent));
        });
    }

    /** The sheet; from Android 5.1 it also says which app was picked (not whether it was sent). */
    private static Intent chooser(Activity activity, Intent intent) {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.LOLLIPOP_MR1) return Intent.createChooser(intent, null);
        listenForChoice(activity.getApplicationContext());
        // Explicit (our package) and mutable: the system adds the picked app to it.
        Intent callback = new Intent(CHOSEN).setPackage(activity.getPackageName());
        int flags = PendingIntent.FLAG_UPDATE_CURRENT
            | (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S ? PendingIntent.FLAG_MUTABLE : 0);
        PendingIntent picked = PendingIntent.getBroadcast(activity, 0, callback, flags);
        return Intent.createChooser(intent, null, picked.getIntentSender());
    }

    private static synchronized void listenForChoice(Context app) {
        if (chosenReceiver != null) return;
        chosenReceiver = new BroadcastReceiver() {
            @Override
            public void onReceive(Context context, Intent intent) {
                ComponentName picked = intent.getParcelableExtra(Intent.EXTRA_CHOSEN_COMPONENT);
                StackItBridges.send("OnShareChosen", "|" + (picked == null ? "" : picked.getPackageName()));
            }
        };
        IntentFilter filter = new IntentFilter(CHOSEN);
        // Only our own PendingIntent can reach it.
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            app.registerReceiver(chosenReceiver, filter, Context.RECEIVER_NOT_EXPORTED);
        } else {
            app.registerReceiver(chosenReceiver, filter);
        }
    }
}
