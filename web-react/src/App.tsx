import { RouterProvider } from "react-router-dom";
import router from "./app/routes";
import ThemeProvider from "./shared/theme/ThemeProvider";
import ToastProvider from "./shared/components/feedback/ToastProvider";
import AuthProvider from "./shared/auth/AuthProvider";

function App() {
  return (
    <ThemeProvider>
      <ToastProvider>
        <AuthProvider>
          <RouterProvider router={router} />
        </AuthProvider>
      </ToastProvider>
    </ThemeProvider>
  );
}
export default App;
