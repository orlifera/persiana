import ServiceManagement
import SwiftUI

struct PanelView: View {
    @State private var login = SMAppService.mainApp.status == .enabled
    @State private var city = store.state.place?.name ?? ""
    private func bind<V: Equatable>(_ k: WritableKeyPath<AppState, V>) -> Binding<V> { Binding(get: { store.state[keyPath: k] }, set: { v in store.update { $0[keyPath: k] = v } }) }
    var body: some View {
        VStack(alignment: .leading, spacing: 16) {
            HStack { Text("Persiana").font(.system(size: 20, weight: .semibold)); Spacer(); Toggle("Show the light", isOn: bind(\.on)).toggleStyle(.switch).labelsHidden() }
            TimelineView(.periodic(from: .now, by: 60)) { _ in Text([Room.shared.summary, Room.shared.place?.name].compactMap { $0 }.joined(separator: " in ")).foregroundStyle(.secondary) }
            Picker("Window", selection: bind(\.pattern)) { Text("Blind").tag(Pattern.blinds); Text("Panes").tag(Pattern.panes); Text("Leaves").tag(Pattern.leaves) }.pickerStyle(.segmented).labelsHidden()
            VStack(alignment: .leading, spacing: 4) {
                HStack { Text("Strength"); Spacer(); Text(store.state.strength, format: .percent.precision(.fractionLength(0))).foregroundStyle(.secondary).monospacedDigit() }
                Slider(value: bind(\.strength), in: 0.2...1) { Text("Strength") }.labelsHidden()
            }
            Divider()
            Toggle("Moonlight at night", isOn: bind(\.moon)); Toggle("Follow the clouds", isOn: bind(\.weather))
            TextField("City", text: $city, prompt: Text("City (from your time zone)")).onSubmit { Task { await Room.shared.choose(city) } }
            if let p = Room.shared.problem { Text(p).font(.callout).foregroundStyle(.red).fixedSize(horizontal: false, vertical: true) }
            Divider()
            Toggle("Open at login", isOn: Binding(get: { login }, set: { on in
                guard customData == nil else { return }
                try? on ? SMAppService.mainApp.register() : SMAppService.mainApp.unregister(); login = SMAppService.mainApp.status == .enabled
            }))
            HStack { Spacer(); Button("Quit") { NSApp.terminate(nil) } }
        }.toggleStyle(.checkbox).padding(20).frame(width: 310)
    }
}
