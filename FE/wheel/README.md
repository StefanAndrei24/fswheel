# Release Name Wheel frontend

Flutter Web client for Release Name Wheel.

```powershell
flutter pub get
flutter analyze
flutter test
flutter run -d chrome --dart-define=API_BASE_URL=http://localhost:5020
```

Without `API_BASE_URL`, the application resolves API requests against the browser origin. Clean path URLs and direct routes are configured through `go_router`.
