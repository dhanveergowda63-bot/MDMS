import "../components/feedback/feedback.css";

export default function ServerError() {
  return (
    <main className="utility-page">
      <section className="card utility-page__card">
        <p className="utility-page__code mono">500</p>
        <h1>Something went wrong</h1>
      </section>
    </main>
  );
}
