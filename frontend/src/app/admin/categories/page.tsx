import { NamedCrud } from "@/components/NamedCrud";

export default function Page() {
  return <NamedCrud title="Danh mục" path="categories" columns={[{ key: "name", label: "Tên" }, { key: "slug", label: "Slug" }]}
    fields={[{ name: "name", label: "Tên", required: true }, { name: "slug", label: "Slug (để trống sẽ tự sinh)" }, { name: "parentId", label: "Danh mục cha", parent: true }]} />;
}
