package com.metaphasegames.farmer;

import android.app.Activity;
import android.app.Application;
import android.content.Context;
import android.content.ContextWrapper;
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;

import com.google.android.gms.common.api.ApiException;
import com.google.android.gms.games.AnnotatedData;
import com.google.android.gms.games.AuthenticationResult;
import com.google.android.gms.games.GamesSignInClient;
import com.google.android.gms.games.PlayGames;
import com.google.android.gms.games.PlayGamesSdk;
import com.google.android.gms.games.Player;
import com.google.android.gms.games.SnapshotsClient;
import com.google.android.gms.games.snapshot.Snapshot;
import com.google.android.gms.games.snapshot.SnapshotContents;
import com.google.android.gms.games.snapshot.SnapshotMetadata;
import com.google.android.gms.games.snapshot.SnapshotMetadataBuffer;
import com.google.android.gms.games.snapshot.SnapshotMetadataChange;
import com.google.android.gms.tasks.Task;

import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.util.List;
import java.util.concurrent.CopyOnWriteArrayList;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;

/**
 * Google Play Games for the cloud save (Phase 2 plan, M6): signs the player in and keeps one saved game, called by
 * Game.Cloud.PlayGamesCloud. Nothing here decides anything about the farm. Two phones that stored one at the same time
 * are not settled by Google's own rules (they would throw one of them away): both texts go to the game, which joins them
 * and stores the answer. Everything runs on a thread of its own, one thing after the other. The game asks one thing at a
 * time; an answer that comes after it has asked for the next one is dropped.
 */
public final class CloudGames {
    /** The answers. An error is a short code, "" when all went well. */
    public interface Listener {
        void onAccount(boolean signedIn, String id, String name, String error);

        /**
         * What is stored ("": nothing yet), and when another phone was faster, the one this phone stored (else null).
         * Also comes instead of onStored, when something was stored in between.
         */
        void onOpened(String error, String stored, String mine, boolean fresh);

        /** Arrived: it is on Google's servers, not only on its way there. */
        void onStored(String error, boolean arrived);
    }

    private interface Step { void run() throws Exception; }
    private interface Next<T> { void run(Task<T> answer) throws Exception; }
    private interface Failed { void with(String error); }

    private final Activity activity;
    private final Listener listener;
    private final ExecutorService work = Executors.newSingleThreadExecutor();
    private int turn;                                   // counts what the game has asked for
    private LateStart library;                          // null: not started yet (Android's main thread only)
    private Snapshot open;                              // opened, not written or closed yet
    private SnapshotsClient.SnapshotConflict conflict;  // two games for the one place

    public CloudGames(Activity activity, Listener listener) {
        this.activity = activity;
        this.listener = listener;
    }

    // ---------- the player ----------

    /**
     * Who is signed in. The first call starts Google's library. Without tapped it signs the player in by itself if it can
     * do so without a window, and tries that once; with it (the player tapped for it) its window may come up.
     */
    public void account(final boolean tapped) {
        ask(() -> {
            final int mine = turn;
            activity.runOnUiThread(() -> {
                String problem = "";
                try {
                    if (library == null) library = LateStart.begin(activity.getApplication());
                    if (tapped) library.shown(activity); else library.created(activity);
                } catch (Exception e) { problem = code(e); }
                final String failed = problem;
                work.execute(() -> {
                    if (mine != turn) return;
                    if (failed.isEmpty()) step(() -> signIn(tapped), this::noAccount);
                    else noAccount(failed);
                });
            });
        }, this::noAccount);
    }

    private void signIn(boolean tapped) {
        GamesSignInClient client = PlayGames.getGamesSignInClient(activity);
        then(tapped ? client.signIn() : client.isAuthenticated(), t -> {
            if (signedIn(t)) player(); else noAccount(error(t));
        }, this::noAccount);
    }

    private static boolean signedIn(Task<AuthenticationResult> t) {
        return t.isSuccessful() && t.getResult().isAuthenticated();
    }

    private void player() {
        then(PlayGames.getPlayersClient(activity).getCurrentPlayer(), t -> {
            if (!t.isSuccessful()) { noAccount(error(t)); return; }
            Player p = t.getResult();
            listener.onAccount(true, p.getPlayerId(), p.getDisplayName(), "");
        }, this::noAccount);
    }

    private void noAccount(String error) { listener.onAccount(false, "", "", error); }

    /**
     * Google's library is made to start together with the app: it signs the player in when it sees the first screen being
     * created, once, and opens its window only over a screen it has seen coming up. The game starts it later (in some
     * countries the player has to say yes first), when the only screen has long been there: it would do neither. It
     * listens for screens at the app object. This stands in for that one and tells it about the screen that is there, but
     * not before the player has tapped: until then it can open no window.
     * Checked with the code of play-services-games-v2 22.1.0; to be checked again with another version.
     */
    private static final class LateStart extends Application {
        private final Application app;
        private final List<ActivityLifecycleCallbacks> listening = new CopyOnWriteArrayList<>();
        private boolean tapped;

        private LateStart(Application app) {
            this.app = app;
            attachBaseContext(app);
        }

        static LateStart begin(Application app) {
            final LateStart late = new LateStart(app);
            PlayGamesSdk.initialize(new ContextWrapper(app) {
                @Override public Context getApplicationContext() { return late; }
            });
            return late;
        }

        /** The library begins to sign in. */
        void created(Activity activity) {
            for (ActivityLifecycleCallbacks c : listening) c.onActivityCreated(activity, null);
        }

        /** From now on the library knows the game's screen, and its window may come up over it. */
        void shown(Activity activity) {
            if (!tapped) {
                tapped = true;
                for (ActivityLifecycleCallbacks c : listening) app.registerActivityLifecycleCallbacks(c);
            }
            for (ActivityLifecycleCallbacks c : listening) c.onActivityStarted(activity);
        }

        @Override public void registerActivityLifecycleCallbacks(ActivityLifecycleCallbacks c) {
            listening.add(c);
            if (tapped) app.registerActivityLifecycleCallbacks(c);
        }

        @Override public void unregisterActivityLifecycleCallbacks(ActivityLifecycleCallbacks c) {
            listening.remove(c);
            if (tapped) app.unregisterActivityLifecycleCallbacks(c);
        }
    }

    // ---------- the saved game ----------

    /** Asks the server for the newest one, or takes what this phone has while there is no connection. */
    public void open(final String name) {
        ask(() -> {
            letGo();
            then(snapshots().load(true), listed -> {
                boolean fresh = false, known = false;
                if (listed.isSuccessful()) {
                    AnnotatedData<SnapshotMetadataBuffer> answer = listed.getResult();
                    SnapshotMetadataBuffer list = answer.get();
                    fresh = list != null && !answer.isStale();
                    if (list != null) {
                        for (SnapshotMetadata m : list) known |= name.equals(m.getUniqueName());
                        list.release();
                    }
                }
                if (fresh && !known) { listener.onOpened("", "", null, true); return; }
                final boolean asked = fresh;
                place(name, false, t -> opened(t, asked), this::notOpened);
            }, this::notOpened);
        }, this::notOpened);
    }

    private void opened(Task<SnapshotsClient.DataOrConflict<Snapshot>> t, boolean fresh) throws IOException {
        if (!t.isSuccessful()) { notOpened(error(t)); return; }
        SnapshotsClient.DataOrConflict<Snapshot> found = t.getResult();
        if (found.isConflict()) {
            conflict = found.getConflict();
            listener.onOpened("", text(conflict.getSnapshot()), text(conflict.getConflictingSnapshot()), false);
            return;
        }
        open = found.getData();
        listener.onOpened("", text(open), null, fresh && !open.getMetadata().hasChangePending());
    }

    private void notOpened(String error) {
        letGo();
        listener.onOpened(error, null, null, false);
    }

    /** Writes the game in the place that open() found, and closes it. */
    public void store(final String name, final String text, final String description, final long playedMs, final long progress, final String coverFile) {
        ask(() -> {
            final SnapshotMetadataChange about = about(description, playedMs, progress, coverFile);
            final byte[] bytes = text.getBytes(StandardCharsets.UTF_8);
            if (conflict != null) { settle(bytes, about); return; }
            if (open != null) { commit(bytes, about); return; }
            place(name, true, t -> {
                if (!t.isSuccessful()) { notStored(error(t)); return; }
                boolean empty = !t.getResult().isConflict() && text(t.getResult().getData()).isEmpty();
                if (!empty) { opened(t, false); return; }   // another phone was faster
                open = t.getResult().getData();
                commit(bytes, about);
            }, this::notStored);
        }, this::notStored);
    }

    /** On the way out of the game: stores it only if the place still holds the game that begins like this. */
    public void storeIfUnchanged(final String name, final String start, final String text, final String description, final long playedMs, final long progress,
                                 final String coverFile) {
        ask(() -> {
            letGo();
            final SnapshotMetadataChange about = about(description, playedMs, progress, coverFile);
            place(name, false, t -> {
                if (!t.isSuccessful()) { notStored(error(t)); return; }
                if (t.getResult().isConflict()) { notStored("changed"); return; }
                open = t.getResult().getData();
                if (text(open).startsWith(start)) commit(text.getBytes(StandardCharsets.UTF_8), about);
                else notStored("changed");
            }, this::notStored);
        }, this::notStored);
    }

    /** Opens the saved game's place. One that comes when the game no longer waits for it is closed again. */
    private void place(String name, boolean create, Next<SnapshotsClient.DataOrConflict<Snapshot>> next, Failed failed) {
        final int mine = turn;
        snapshots().open(name, create, SnapshotsClient.RESOLUTION_POLICY_MANUAL).addOnCompleteListener(work, t -> {
            if (mine == turn) step(() -> next.run(t), failed);
            else if (t.isSuccessful() && !t.getResult().isConflict()) snapshots().discardAndClose(t.getResult().getData());
        });
    }

    private void commit(byte[] bytes, SnapshotMetadataChange about) throws IOException {
        Snapshot s = open;
        if (!s.getSnapshotContents().writeBytes(bytes)) throw new IOException();
        open = null;
        then(snapshots().commitAndClose(s, about), t -> {
            if (t.isSuccessful()) listener.onStored("", !t.getResult().hasChangePending());
            else notStored(error(t));
        }, this::notStored);
    }

    /** The game has joined the two: its answer takes their place on the server at once. */
    private void settle(byte[] bytes, SnapshotMetadataChange about) throws IOException {
        SnapshotsClient.SnapshotConflict c = conflict;
        conflict = null;
        SnapshotContents contents = c.getResolutionSnapshotContents();
        if (contents == null || !contents.writeBytes(bytes)) throw new IOException();
        then(snapshots().resolveConflict(c.getConflictId(), c.getSnapshot().getMetadata().getSnapshotId(), about, contents), t -> {
            if (!t.isSuccessful()) { notStored(error(t)); return; }
            if (t.getResult().isConflict()) { opened(t, false); return; }   // yet another one meanwhile
            open = t.getResult().getData();
            letGo();
            listener.onStored("", true);
        }, this::notStored);
    }

    private void notStored(String error) {
        letGo();
        listener.onStored(error, false);
    }

    /** Leaves the opened game as it is. The game no longer waits for an answer. */
    public void close() { ask(this::letGo, error -> { }); }

    private void letGo() {
        Snapshot s = open;
        open = null;
        conflict = null;
        if (s != null) snapshots().discardAndClose(s);
    }

    // ---------- small things ----------

    private SnapshotsClient snapshots() { return PlayGames.getSnapshotsClient(activity); }

    private static String text(Snapshot s) throws IOException {
        byte[] bytes = s.getSnapshotContents().readFully();
        return bytes == null ? "" : new String(bytes, StandardCharsets.UTF_8);
    }

    private static SnapshotMetadataChange about(String description, long playedMs, long progress, String coverFile) {
        SnapshotMetadataChange.Builder b = new SnapshotMetadataChange.Builder()
                .setDescription(description).setPlayedTimeMillis(playedMs).setProgressValue(progress);
        Bitmap cover = coverFile == null || coverFile.isEmpty() ? null : BitmapFactory.decodeFile(coverFile);
        if (cover != null) b.setCoverImage(cover);
        return b.build();
    }

    /** The game asks for something new. */
    private void ask(Step first, Failed failed) {
        work.execute(() -> {
            turn++;
            step(first, failed);
        });
    }

    /** Goes on with Google's answer, unless the game has asked for something else meanwhile. */
    private <T> void then(Task<T> task, Next<T> next, Failed failed) {
        final int mine = turn;
        task.addOnCompleteListener(work, t -> { if (mine == turn) step(() -> next.run(t), failed); });
    }

    private static void step(Step step, Failed failed) {
        try { step.run(); }
        catch (Exception e) { failed.with(code(e)); }
    }

    private static String error(Task<?> t) { return t.isSuccessful() ? "" : code(t.getException()); }

    /** Never the library's own message: it can name the player. */
    private static String code(Exception e) {
        if (e instanceof SnapshotsClient.SnapshotContentUnavailableApiException) return "content_unavailable";
        if (e instanceof ApiException) return "api_" + ((ApiException) e).getStatusCode();
        return e == null ? "unknown" : e.getClass().getSimpleName();
    }
}
