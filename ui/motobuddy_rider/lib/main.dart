import 'package:material_ui/material_ui.dart';

import 'api.dart';
import 'community.dart';
import 'help.dart';
import 'messages.dart';
import 'rides.dart';
import 'rider_tools_ui.dart';
import 'routes.dart';
import 'widgets.dart';

void main() => runApp(const Motobuddy());

class Motobuddy extends StatefulWidget {
  const Motobuddy({super.key});

  @override
  State<Motobuddy> createState() => _MotobuddyState();
}

class _MotobuddyState extends State<Motobuddy> {
  final api = Api();
  Json? profile;
  int tab = 0;

  @override
  void dispose() {
    api.close();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => MaterialApp(
    title: 'motobuddy.ba',
    theme: ThemeData(
      colorScheme: ColorScheme.fromSeed(seedColor: const Color(0xffad491a)),
      inputDecorationTheme: const InputDecorationTheme(
        border: OutlineInputBorder(),
      ),
    ),
    home: profile == null
        ? AuthScreen(
            api,
            (value) => setState(() {
              profile = value;
              tab = 0;
            }),
          )
        : Scaffold(
            appBar: AppBar(
              title: Text(
                ['Home', 'Routes', 'Group rides', 'Messages', 'Profile'][tab],
              ),
              actions: [
                Builder(
                  builder: (context) => IconButton(
                    icon: const Icon(Icons.notifications_outlined),
                    tooltip: 'Notifications',
                    onPressed: () => Navigator.of(context).push(
                      MaterialPageRoute(
                        builder: (_) =>
                            NotificationScreen(api, profile!['id'] as int),
                      ),
                    ),
                  ),
                ),
              ],
            ),
            body: Center(
              child: ConstrainedBox(
                constraints: const BoxConstraints(maxWidth: 950),
                child: switch (tab) {
                  0 => CommunityHome(api, profile!['id'] as int),
                  1 => RoutesView(api, profile!['id'] as int),
                  2 => RidesView(api, profile!['id'] as int),
                  3 => MessagesScreen(api, profile!['id'] as int),
                  _ => ProfileView(
                    api,
                    profile!,
                    (value) => setState(() => profile = value),
                    () => setState(() {
                      api.token = null;
                      profile = null;
                    }),
                  ),
                },
              ),
            ),
            bottomNavigationBar: NavigationBar(
              selectedIndex: tab,
              onDestinationSelected: (index) => setState(() => tab = index),
              destinations: const [
                NavigationDestination(
                  icon: Icon(Icons.home_outlined),
                  label: 'Home',
                ),
                NavigationDestination(
                  icon: Icon(Icons.route_outlined),
                  label: 'Routes',
                ),
                NavigationDestination(
                  icon: Icon(Icons.groups_outlined),
                  label: 'Rides',
                ),
                NavigationDestination(
                  icon: Icon(Icons.chat_bubble_outline),
                  label: 'Messages',
                ),
                NavigationDestination(
                  icon: Icon(Icons.person_outline),
                  label: 'Profile',
                ),
              ],
            ),
          ),
  );
}

class AuthScreen extends StatefulWidget {
  const AuthScreen(
    this.api,
    this.onLogin, {
    super.key,
    this.allowRegistration = true,
  });
  final bool allowRegistration;
  final Api api;
  final ValueChanged<Json> onLogin;

  @override
  State<AuthScreen> createState() => _AuthScreenState();
}

class _AuthScreenState extends State<AuthScreen> {
  final form = GlobalKey<FormState>();
  final email = TextEditingController();
  final password = TextEditingController();
  final name = TextEditingController();
  bool register = false;
  bool busy = false;

  @override
  void dispose() {
    for (final field in [email, password, name]) {
      field.dispose();
    }
    super.dispose();
  }

  Future<void> submit() async {
    if (!form.currentState!.validate()) return;
    setState(() => busy = true);
    await perform(context, () async {
      final credentials = {
        'email': email.text.trim(),
        'password': password.text,
      };
      if (register) {
        await widget.api.request(
          'accounts/register',
          method: 'POST',
          body: {...credentials, 'displayName': name.text.trim()},
        );
        if (mounted) setState(() => register = false);
      }
      final result = await widget.api.object(
        'accounts/login',
        method: 'POST',
        body: credentials,
      );
      if (!mounted) return;
      widget.api.token = result['accessToken'] as String;
      widget.onLogin(result['profile'] as Json);
    });
    if (mounted) setState(() => busy = false);
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    body: SafeArea(
      child: Center(
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(24),
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 400),
            child: Form(
              key: form,
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  const Icon(Icons.two_wheeler, size: 54),
                  Text(
                    'motobuddy.ba',
                    textAlign: TextAlign.center,
                    style: Theme.of(context).textTheme.displaySmall,
                  ),
                  const SizedBox(height: 28),
                  if (register) FormFieldText(name, 'Display name', limit: 80),
                  FormFieldText(email, 'Email'),
                  FormFieldText(password, 'Password', secret: true),
                  FilledButton(
                    onPressed: busy ? null : submit,
                    child: Text(
                      busy
                          ? 'Please wait…'
                          : register
                          ? 'Create account'
                          : 'Sign in',
                    ),
                  ),
                  if (widget.allowRegistration)
                    TextButton(
                      onPressed: busy
                          ? null
                          : () => setState(() => register = !register),
                      child: Text(
                        register ? 'Back to sign in' : 'Create a rider account',
                      ),
                    ),
                ],
              ),
            ),
          ),
        ),
      ),
    ),
  );
}

class ProfileView extends StatefulWidget {
  const ProfileView(
    this.api,
    this.profile,
    this.onUpdate,
    this.onSignOut, {
    super.key,
  });
  final Api api;
  final Json profile;
  final ValueChanged<Json> onUpdate;
  final VoidCallback onSignOut;

  @override
  State<ProfileView> createState() => _ProfileViewState();
}

class _ProfileViewState extends State<ProfileView> {
  final form = GlobalKey<FormState>();
  late final name = TextEditingController(
    text: widget.profile['displayName'] as String,
  );
  late final motorcycle = TextEditingController(
    text: widget.profile['motorcycleType'] as String?,
  );
  late final interests = TextEditingController(
    text: widget.profile['interests'] as String?,
  );
  bool busy = false;

  @override
  void dispose() {
    for (final field in [name, motorcycle, interests]) {
      field.dispose();
    }
    super.dispose();
  }

  Future<void> save() async {
    if (!form.currentState!.validate()) return;
    setState(() => busy = true);
    await perform(context, () async {
      final profile = await widget.api.object(
        'accounts/me',
        method: 'PUT',
        body: {
          'displayName': name.text.trim(),
          'motorcycleType': motorcycle.text.trim(),
          'interests': interests.text.trim(),
        },
      );
      if (!mounted) return;
      widget.onUpdate(profile);
      ScaffoldMessenger.of(
        context,
      ).showSnackBar(const SnackBar(content: Text('Profile saved')));
    });
    if (mounted) setState(() => busy = false);
  }

  @override
  Widget build(BuildContext context) {
    final riderId = widget.profile['id'] as int;
    return Form(
      key: form,
      child: ListView(
        padding: const EdgeInsets.all(20),
        children: [
          Text(
            widget.profile['email'] as String,
            style: Theme.of(context).textTheme.titleLarge,
          ),
          const SizedBox(height: 16),
          FormFieldText(name, 'Display name', limit: 80),
          FormFieldText(motorcycle, 'Motorcycle', required: false, limit: 80),
          FormFieldText(interests, 'Interests', required: false, limit: 500),
          FilledButton(
            onPressed: busy ? null : save,
            child: const Text('Save profile'),
          ),
          for (final (title, path) in [
            ('My routes', 'routes/mine'),
            ('Favorites', 'routes/favorites'),
          ])
            ListTile(
              title: Text(title),
              trailing: const Icon(Icons.chevron_right),
              onTap: () => Navigator.of(context).push(
                MaterialPageRoute(
                  builder: (_) => Scaffold(
                    appBar: AppBar(title: Text(title)),
                    body: RouteEntries(widget.api, riderId, path),
                  ),
                ),
              ),
            ),
          ListTile(
            title: const Text('My rides'),
            trailing: const Icon(Icons.chevron_right),
            onTap: () => Navigator.of(context).push(
              MaterialPageRoute(
                builder: (_) => Scaffold(
                  appBar: AppBar(title: const Text('My rides')),
                  body: RideEntries(widget.api, riderId, 'rides/mine'),
                ),
              ),
            ),
          ),
          ListTile(
            title: const Text('Saved searches'),
            trailing: const Icon(Icons.chevron_right),
            onTap: () => Navigator.of(context).push(
              MaterialPageRoute(
                builder: (_) => SavedSearchesScreen(
                  widget.api,
                  (kind, path) => kind == 'route'
                      ? RouteEntries(widget.api, riderId, path)
                      : RideEntries(widget.api, riderId, path),
                ),
              ),
            ),
          ),
          ListTile(
            title: const Text('Notification preferences'),
            trailing: const Icon(Icons.chevron_right),
            onTap: () => Navigator.of(context).push(
              MaterialPageRoute(builder: (_) => PreferencesScreen(widget.api)),
            ),
          ),
          ListTile(
            title: const Text('Support'),
            trailing: const Icon(Icons.chevron_right),
            onTap: () => Navigator.of(context).push(
              MaterialPageRoute(builder: (_) => SupportScreen(widget.api)),
            ),
          ),
          ListTile(
            title: const Text('Blocked riders'),
            trailing: const Icon(Icons.chevron_right),
            onTap: () => Navigator.of(context).push(
              MaterialPageRoute(
                builder: (_) => BlockedRidersScreen(widget.api),
              ),
            ),
          ),
          OutlinedButton(
            onPressed: busy ? null : widget.onSignOut,
            child: const Text('Sign out'),
          ),
        ],
      ),
    );
  }
}

class NotificationScreen extends StatelessWidget {
  const NotificationScreen(this.api, this.riderId, {super.key});
  final Api api;
  final int riderId;
  static const labels = {
    'rideUpdated': 'A ride was updated',
    'rideCancelled': 'A ride was cancelled',
    'rideRequested': 'A rider requested a spot',
    'rideJoined': 'A rider joined your ride',
    'rideWithdrawn': 'A rider withdrew',
    'rideAccepted': 'Your ride request was accepted',
    'rideDeclined': 'Your ride request was declined',
    'rideRemoved': 'You were removed from a ride',
  };

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(
      title: const Text('Notifications'),
      actions: [
        TextButton(
          onPressed: () => Navigator.of(context).push(
            MaterialPageRoute(
              builder: (_) => Scaffold(
                appBar: AppBar(title: const Text('Platform notices')),
                body: PlatformNotices(api),
              ),
            ),
          ),
          child: const Text('Platform notices'),
        ),
      ],
    ),
    body: Entries(
      load: () async {
        final groups = await Future.wait([
          api.page('notifications'),
          api.page('rider-tools/notices'),
        ]);
        return [
          ...groups[0],
          ...groups[1].map((notice) => {...notice, 'feature': true}),
        ]..sort(
          (a, b) =>
              (b['createdAt'] as String).compareTo(a['createdAt'] as String),
        );
      },
      empty: 'No notifications yet',
      tile: (context, notification, refresh) => ListTile(
        leading: Icon(
          notification['isRead'] == true
              ? Icons.notifications_none
              : Icons.notifications_active,
        ),
        title: Text(
          notification['text'] as String? ??
              labels[notification['type']] ??
              'Ride notification',
        ),
        subtitle: Text(localDate(context, notification['createdAt'] as String)),
        onTap: () => perform(context, () async {
          if (notification['isRead'] == false) {
            final source = notification['feature'] == true
                ? 'rider-tools/notices'
                : 'notifications';
            await api.request(
              "$source/${notification['id']}/read",
              method: 'PUT',
            );
          }
          if (!context.mounted) return;
          final id = notification['rideId'] as int?;
          final route = notification['routeId'] as int?;
          final peer = notification['peerId'] as int?;
          Widget? screen;
          if (id != null && notification['kind'] == 'message') {
            screen = ConversationScreen(api, riderId, 'ride', id, 'Ride chat');
          } else if (id != null) {
            screen = RideDetailsScreen(api, riderId, id);
          } else if (route != null) {
            screen = RouteDetailsScreen(api, riderId, route);
          } else if (peer != null) {
            screen = ConversationScreen(
              api,
              riderId,
              'direct',
              peer,
              'Direct message',
            );
          }
          if (screen != null) {
            final destination = screen;
            await Navigator.of(
              context,
            ).push(MaterialPageRoute(builder: (_) => destination));
          }
          if (context.mounted) refresh();
        }),
      ),
    ),
  );
}
