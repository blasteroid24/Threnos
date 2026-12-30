package com.threnos.playgames;

import android.app.Activity;
import android.util.Log;
import com.google.android.gms.games.AchievementsClient;
import com.google.android.gms.games.AuthenticationResult;
import com.google.android.gms.games.GamesSignInClient;
import com.google.android.gms.games.PlayGames;
import com.google.android.gms.tasks.Task;

/** The player's achievements at Google Play Games. Google keeps them on the phone while it has no internet. */
public final class PlayGamesAchievements {
    private static final String TAG = "Threnos";

    /** Nobody waits for the answer, but Google wants its page to be opened with a number. */
    private static final int PAGE_REQUEST = 9003;

    private PlayGamesAchievements() {
    }

    public interface Listener {
        void onShown();

        void onNotSignedIn();

        void onFault(String message);
    }

    /** For achievements that are reached at once. Whoever has one already keeps it. */
    public static void unlock(Activity activity, String[] ids) {
        whenSignedIn(activity, client -> {
            for (String id : ids) client.unlock(id);
        });
    }

    /** For achievements with steps. Google never goes back to fewer. */
    public static void raise(Activity activity, String[] ids, int[] steps) {
        whenSignedIn(activity, client -> {
            for (int i = 0; i < ids.length; i++) client.setSteps(ids[i], steps[i]);
        });
    }

    /** Google's own page. Asks the player to sign in first, if they are not. */
    public static void show(Activity activity, Listener listener) {
        activity.runOnUiThread(() -> {
            GamesSignInClient signIn = PlayGames.getGamesSignInClient(activity);
            signIn.isAuthenticated().addOnCompleteListener(asked -> {
                if (isSignedIn(asked)) open(activity, listener);
                else signIn.signIn().addOnCompleteListener(answered -> {
                    if (isSignedIn(answered)) open(activity, listener);
                    else if (answered.isSuccessful()) listener.onNotSignedIn();
                    else listener.onFault(String.valueOf(answered.getException()));
                });
            });
        });
    }

    private static void open(Activity activity, Listener listener) {
        PlayGames.getAchievementsClient(activity).getAchievementsIntent()
            .addOnSuccessListener(page -> {
                try {
                    activity.startActivityForResult(page, PAGE_REQUEST);
                    listener.onShown();
                } catch (RuntimeException exception) {
                    listener.onFault(exception.toString());
                }
            })
            .addOnFailureListener(exception -> listener.onFault(exception.toString()));
    }

    /** Whoever is not signed in is not asked here. The game tells everything again the next time. */
    private static void whenSignedIn(Activity activity, Report report) {
        activity.runOnUiThread(() -> PlayGames.getGamesSignInClient(activity).isAuthenticated().addOnCompleteListener(asked -> {
            if (isSignedIn(asked)) report.to(PlayGames.getAchievementsClient(activity));
            else Log.i(TAG, "Play Games: not signed in, no achievements sent. " + asked.getException());
        }));
    }

    private static boolean isSignedIn(Task<AuthenticationResult> answer) {
        return answer.isSuccessful() && answer.getResult().isAuthenticated();
    }

    private interface Report {
        void to(AchievementsClient client);
    }
}
